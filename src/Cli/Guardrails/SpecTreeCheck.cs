using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

using SpecTreeGenerator.Common.Models;
using SpecTreeGenerator.HierarchyOptimization.Guardrails;
using SpecTreeGenerator.Pipeline;

namespace SpecTreeGenerator.Cli.Guardrails
{
    /// <summary>
    /// Implementation of the agent-side `spectree check` pre-check: loads a
    /// generated tree (spectree.json + output files) and runs the machine-
    /// checkable guardrails - hierarchy_policy budgets, parent-chain cycles,
    /// and co-located *.policy.rego policies (OPA when available, audit mode
    /// otherwise). The CI pull-request gate remains authoritative.
    /// </summary>
    public static class SpecTreeCheck
    {
        private static readonly JsonSerializerOptions SerializerOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        /// <summary>
        /// Runs all guardrail checks against the tree in <paramref name="treeDirectory"/>.
        /// Returns the list of deny-level violations; empty means the tree passes.
        /// </summary>
        public static List<string> Run(string treeDirectory)
        {
            ArgumentNullException.ThrowIfNull(treeDirectory);
            var violations = new List<string>();

            var jsonPath = Path.Combine(treeDirectory, SpecTreeJsonWriter.DefaultFileName);
            if (!File.Exists(jsonPath))
            {
                violations.Add($"{SpecTreeJsonWriter.DefaultFileName} not found in {treeDirectory}");
                return violations;
            }

            var document = JsonSerializer.Deserialize<SpecTreeDocumentDto>(File.ReadAllText(jsonPath), SerializerOptions);
            if (document == null)
            {
                violations.Add($"{jsonPath} could not be parsed as a spec-tree document");
                return violations;
            }

            var parentOf = new Dictionary<string, string?>(StringComparer.Ordinal);
            var nodes = new List<SpecTreeNodeDto>();
            Flatten(document.Roots, null, parentOf, nodes);

            var policy = new HierarchyPolicy
            {
                MaxDepth = document.HierarchyPolicy?.MaxDepth,
                NodeBudgetChars = document.HierarchyPolicy?.NodeBudgetChars,
                TotalPromptBudgetChars = document.HierarchyPolicy?.TotalPromptBudgetChars,
                MaxConditionalDepth = document.HierarchyPolicy?.MaxConditionalDepth
            };

            violations.AddRange(SpecTreeValidator.ValidateBudgets(parentOf, id => ContentLengthOf(treeDirectory, id, nodes), policy));
            violations.AddRange(ValidateParentChain(parentOf));

            var policyFiles = SpecTreeValidator.FindPolicyFiles(treeDirectory);
            var inputJson = File.ReadAllText(jsonPath);
            foreach (var policyFile in policyFiles)
            {
                var (evaluated, output) = SpecTreeValidator.EvaluateRegoPolicy(policyFile, inputJson);
                if (!evaluated)
                {
                    Console.Error.WriteLine($"audit: {policyFile}: {output}");
                }
                else if (output.Contains("\"deny\"") && output.Contains("true"))
                {
                    violations.Add($"policy {Path.GetFileName(policyFile)} denied the tree");
                }
            }

            foreach (var node in nodes)
            {
                var mdPath = Path.Combine(treeDirectory, node.OutputFileName);
                if (!File.Exists(mdPath))
                {
                    continue;
                }

                foreach (var proposal in SpecTreeValidator.DetectConditionalSplitProposals(File.ReadAllText(mdPath), policy.MaxConditionalDepth))
                {
                    Console.Error.WriteLine($"proposal: node {node.Id}: {proposal}");
                }
            }

            return violations;
        }

        private static int ContentLengthOf(string treeDirectory, string id, List<SpecTreeNodeDto> nodes)
        {
            var node = nodes.FirstOrDefault(n => n.Id == id);
            if (node == null)
            {
                return 0;
            }

            var mdPath = Path.Combine(treeDirectory, node.OutputFileName);
            return File.Exists(mdPath) ? (int)new FileInfo(mdPath).Length : 0;
        }

        private static List<string> ValidateParentChain(Dictionary<string, string?> parentOf)
        {
            var violations = new List<string>();
            foreach (var id in parentOf.Keys)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal) { id };
                var current = id;
                while (parentOf.TryGetValue(current, out var parent) && parent != null)
                {
                    if (!seen.Add(parent))
                    {
                        violations.Add($"parent chain of {id} contains a cycle at {parent}");
                        break;
                    }

                    current = parent;
                }
            }

            return violations;
        }

        private static void Flatten(
            List<SpecTreeNodeDto> nodes,
            string? parentId,
            Dictionary<string, string?> parentOf,
            List<SpecTreeNodeDto> flat)
        {
            foreach (var node in nodes)
            {
                parentOf[node.Id] = parentId;
                flat.Add(node);
                Flatten(node.Children, node.Id, parentOf, flat);
            }
        }
    }
}