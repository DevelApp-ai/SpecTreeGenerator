using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

using SpecTreeGenerator.Common.Models;

namespace SpecTreeGenerator.HierarchyOptimization.Guardrails
{
    /// <summary>
    /// Machine-checkable guardrails for a spec tree: typed-edge validation
    /// (inherits upward-only, lateral references acyclic), hierarchy_policy
    /// budget enforcement, conditional-split proposals, and discovery/evaluation
    /// of co-located *.policy.rego guardrail files. This is the engine behind
    /// the agent-side `spectree check` pre-check; the CI pull-request gate is
    /// authoritative.
    /// </summary>
    public static class SpecTreeValidator
    {
        private static readonly Regex ConditionalPattern = new Regex(
            @"\b(if|switch)\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Validates typed edges against the tree shape. Inherits edges must point
        /// from a node to one of its ancestors (upward-only); references and
        /// composes edges must not introduce cycles.
        /// </summary>
        /// <param name="edges">The typed edges to validate.</param>
        /// <param name="parentOf">Maps each node id to its parent id (null for roots).</param>
        /// <returns>A list of violation messages; empty means the tree is valid.</returns>
        public static List<string> ValidateTypedEdges(
            IReadOnlyList<SpecEdge> edges,
            IReadOnlyDictionary<string, string?> parentOf)
        {
            ArgumentNullException.ThrowIfNull(edges);
            ArgumentNullException.ThrowIfNull(parentOf);

            var violations = new List<string>();

            foreach (var edge in edges)
            {
                if (edge.Type == SpecEdgeType.Inherits && !IsAncestor(edge.ToId, edge.FromId, parentOf))
                {
                    violations.Add(
                        $"inherits edge {edge.FromId} -> {edge.ToId} is not upward-only: " +
                        $"{edge.ToId} is not an ancestor of {edge.FromId}");
                }
            }

            var adjacency = edges
                .Where(e => e.Type is SpecEdgeType.References or SpecEdgeType.Composes)
                .GroupBy(e => e.FromId)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ToId).ToList());

            foreach (var cycle in FindCycles(adjacency))
            {
                violations.Add($"cycle detected in lateral edges: {string.Join(" -> ", cycle)}");
            }

            return violations;
        }

        /// <summary>
        /// Validates the tree against a hierarchy policy: max depth, per-node
        /// content budget, and total root-to-node prompt-chain budget.
        /// </summary>
        /// <param name="parentOf">Maps each node id to its parent id (null for roots).</param>
        /// <param name="contentLengthOf">Returns the prompt content length of a node.</param>
        /// <param name="policy">The hierarchy policy; null values mean unbounded.</param>
        public static List<string> ValidateBudgets(
            IReadOnlyDictionary<string, string?> parentOf,
            Func<string, int> contentLengthOf,
            HierarchyPolicy? policy)
        {
            ArgumentNullException.ThrowIfNull(parentOf);
            ArgumentNullException.ThrowIfNull(contentLengthOf);

            var violations = new List<string>();
            if (policy == null)
            {
                return violations;
            }

            foreach (var id in parentOf.Keys)
            {
                var chain = ChainRootToNode(id, parentOf);
                var depth = chain.Count - 1;

                if (policy.MaxDepth.HasValue && depth > policy.MaxDepth.Value)
                {
                    violations.Add(
                        $"node {id} is at depth {depth}, exceeding max_depth {policy.MaxDepth.Value}");
                }

                if (policy.NodeBudgetChars.HasValue)
                {
                    var nodeLength = contentLengthOf(id);
                    if (nodeLength > policy.NodeBudgetChars.Value)
                    {
                        violations.Add(
                            $"node {id} is {nodeLength} chars, exceeding node_budget_chars {policy.NodeBudgetChars.Value}");
                    }
                }

                if (policy.TotalPromptBudgetChars.HasValue)
                {
                    var total = chain.Sum(contentLengthOf);
                    if (total > policy.TotalPromptBudgetChars.Value)
                    {
                        violations.Add(
                            $"prompt chain for {id} is {total} chars, exceeding total_prompt_budget_chars {policy.TotalPromptBudgetChars.Value}");
                    }
                }
            }

            return violations;
        }

        /// <summary>
        /// Heuristic detector for the conditional-split rule: an .ai/.md intent
        /// containing if/else/switch branching over a business discriminator is a
        /// candidate for one child intent per branch (the discriminator stays in
        /// the parent as a routing rule). Returns at most
        /// <paramref name="maxConditionalDepth"/> proposals (null = no cap).
        /// Proposals only; the split itself is approved at the Intent Seat.
        /// </summary>
        public static List<string> DetectConditionalSplitProposals(string content, int? maxConditionalDepth)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return new List<string>();
            }

            var matches = ConditionalPattern.Matches(content);
            var proposals = new List<string>();
            foreach (Match match in matches)
            {
                if (maxConditionalDepth.HasValue && proposals.Count >= maxConditionalDepth.Value)
                {
                    break;
                }

                var lineStart = content.LastIndexOf('\n', Math.Max(0, match.Index - 1)) + 1;
                var lineEnd = content.IndexOf('\n', match.Index);
                var line = content.Substring(lineStart, (lineEnd < 0 ? content.Length : lineEnd) - lineStart).Trim();
                proposals.Add($"conditional at '{line}' - propose one child intent per branch, discriminator stays in parent");
            }

            return proposals;
        }

        /// <summary>
        /// Discovers co-located guardrail policy files (*.policy.rego) under a
        /// tree root.
        /// </summary>
        public static List<string> FindPolicyFiles(string rootDirectory)
        {
            ArgumentNullException.ThrowIfNull(rootDirectory);
            if (!Directory.Exists(rootDirectory))
            {
                return new List<string>();
            }

            return Directory
                .EnumerateFiles(rootDirectory, "*.policy.rego", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// Evaluates a single *.policy.rego file with the OPA CLI when it is on
        /// PATH. When OPA is not installed the policy is reported in audit mode
        /// (warn, not deny) - the CI gate with OPA installed stays authoritative.
        /// Returns (evaluated, output).
        /// </summary>
        public static (bool Evaluated, string Output) EvaluateRegoPolicy(string policyFile, string inputJson)
        {
            ArgumentNullException.ThrowIfNull(policyFile);
            ArgumentNullException.ThrowIfNull(inputJson);

            var startInfo = new ProcessStartInfo
            {
                FileName = "opa",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("eval");
            startInfo.ArgumentList.Add("--format=json");
            startInfo.ArgumentList.Add("--input");
            startInfo.ArgumentList.Add("-");
            startInfo.ArgumentList.Add(policyFile);

            try
            {
                using var process = new Process { StartInfo = startInfo };
                var stdout = new StringBuilder();
                var stderr = new StringBuilder();
                process.OutputDataReceived += (_, e) => { if (e.Data != null) stdout.AppendLine(e.Data); };
                process.ErrorDataReceived += (_, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };

                process.Start();
                process.StandardInput.Write(inputJson);
                process.StandardInput.Close();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit(10_000);

                var output = process.ExitCode == 0
                    ? stdout.ToString()
                    : $"opa exited with code {process.ExitCode}: {stderr}";
                return (true, output);
            }
            catch (Exception)
            {
                return (false, "opa not available on PATH - audit mode (warn only)");
            }
        }

        private static bool IsAncestor(string candidateAncestor, string nodeId, IReadOnlyDictionary<string, string?> parentOf)
        {
            var current = nodeId;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (parentOf.TryGetValue(current, out var parent) && parent != null)
            {
                if (parent == candidateAncestor)
                {
                    return true;
                }

                if (!seen.Add(current))
                {
                    return false;
                }

                current = parent;
            }

            return false;
        }

        private static List<List<string>> FindCycles(IReadOnlyDictionary<string, List<string>> adjacency)
        {
            var cycles = new List<List<string>>();
            var state = new Dictionary<string, int>(StringComparer.Ordinal); // 0=unvisited implicit, 1=in stack, 2=done
            var stack = new List<string>();

            foreach (var start in adjacency.Keys)
            {
                if (state.TryGetValue(start, out var s) && s == 2)
                {
                    continue;
                }

                Visit(start, adjacency, state, stack, cycles);
            }

            return cycles;
        }

        private static void Visit(
            string node,
            IReadOnlyDictionary<string, List<string>> adjacency,
            Dictionary<string, int> state,
            List<string> stack,
            List<List<string>> cycles)
        {
            state[node] = 1;
            stack.Add(node);

            if (adjacency.TryGetValue(node, out var targets))
            {
                foreach (var target in targets)
                {
                    if (!state.TryGetValue(target, out var targetState))
                    {
                        Visit(target, adjacency, state, stack, cycles);
                    }
                    else if (targetState == 1)
                    {
                        var cycleStart = stack.IndexOf(target);
                        if (cycleStart >= 0)
                        {
                            cycles.Add(stack.GetRange(cycleStart, stack.Count - cycleStart).ToList());
                        }
                    }
                }
            }

            stack.RemoveAt(stack.Count - 1);
            state[node] = 2;
        }

        private static List<string> ChainRootToNode(string nodeId, IReadOnlyDictionary<string, string?> parentOf)
        {
            var chain = new List<string>();
            var current = nodeId;
            var seen = new HashSet<string>(StringComparer.Ordinal) { nodeId };
            chain.Add(current);
            while (parentOf.TryGetValue(current, out var parent) && parent != null && seen.Add(parent))
            {
                chain.Add(parent);
                current = parent;
            }

            chain.Reverse();
            return chain;
        }
    }
}