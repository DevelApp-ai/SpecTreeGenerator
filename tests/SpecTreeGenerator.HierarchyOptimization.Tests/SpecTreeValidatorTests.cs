using System;
using System.Collections.Generic;
using System.IO;

using SpecTreeGenerator.Common.Models;
using SpecTreeGenerator.HierarchyOptimization.Guardrails;

using Xunit;

namespace SpecTreeGenerator.HierarchyOptimization.Tests;

public class SpecTreeValidatorTests
{
    [Fact]
    public void ValidateBudgets_NoPolicy_ReturnsNoViolations()
    {
        var parentOf = new Dictionary<string, string?>
        {
            ["a"] = null,
            ["b"] = "a",
            ["c"] = "b"
        };
        var lengths = new Dictionary<string, int> { ["a"] = 10, ["b"] = 20, ["c"] = 30 };

        var violations = SpecTreeValidator.ValidateBudgets(parentOf, id => lengths[id], new HierarchyPolicy());

        Assert.Empty(violations);
    }

    [Fact]
    public void ValidateBudgets_ExceededMaxDepth_ReturnsViolation()
    {
        var parentOf = new Dictionary<string, string?>
        {
            ["a"] = null,
            ["b"] = "a",
            ["c"] = "b"
        };
        var policy = new HierarchyPolicy { MaxDepth = 2 };

        var violations = SpecTreeValidator.ValidateBudgets(parentOf, _ => 1, policy);

        Assert.Single(violations);
        Assert.Contains("c", violations[0]);
    }

    [Fact]
    public void ValidateBudgets_NodeOverBudget_ReturnsViolation()
    {
        var parentOf = new Dictionary<string, string?> { ["a"] = null, ["b"] = "a" };
        var lengths = new Dictionary<string, int> { ["a"] = 100, ["b"] = 5000 };
        var policy = new HierarchyPolicy { NodeBudgetChars = 1000 };

        var violations = SpecTreeValidator.ValidateBudgets(parentOf, id => lengths[id], policy);

        Assert.Single(violations);
        Assert.Contains("b", violations[0]);
    }

    [Fact]
    public void ValidateBudgets_TotalOverBudget_ReturnsViolation()
    {
        var parentOf = new Dictionary<string, string?> { ["a"] = null, ["b"] = "a" };
        var lengths = new Dictionary<string, int> { ["a"] = 600, ["b"] = 600 };
        var policy = new HierarchyPolicy { TotalPromptBudgetChars = 1000 };

        var violations = SpecTreeValidator.ValidateBudgets(parentOf, id => lengths[id], policy);

        Assert.Single(violations);
        Assert.Contains("total", violations[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateTypedEdges_UpwardInheritanceAcrossLevels_IsAllowed()
    {
        var parentOf = new Dictionary<string, string?>
        {
            ["parent"] = null,
            ["child"] = "parent"
        };
        var edges = new List<SpecEdge>
        {
            new SpecEdge { FromId = "child", ToId = "parent", Type = SpecEdgeType.Inherits }
        };

        var violations = SpecTreeValidator.ValidateTypedEdges(edges, parentOf);

        Assert.Empty(violations);
    }

    [Fact]
    public void ValidateTypedEdges_DownwardInheritance_IsRejected()
    {
        var parentOf = new Dictionary<string, string?>
        {
            ["parent"] = null,
            ["child"] = "parent"
        };
        var edges = new List<SpecEdge>
        {
            new SpecEdge { FromId = "parent", ToId = "child", Type = SpecEdgeType.Inherits }
        };

        var violations = SpecTreeValidator.ValidateTypedEdges(edges, parentOf);

        Assert.Single(violations);
        Assert.Contains("upward", violations[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateTypedEdges_ReferenceCycle_IsRejected()
    {
        var parentOf = new Dictionary<string, string?>
        {
            ["a"] = null,
            ["b"] = null
        };
        var edges = new List<SpecEdge>
        {
            new SpecEdge { FromId = "a", ToId = "b", Type = SpecEdgeType.References },
            new SpecEdge { FromId = "b", ToId = "a", Type = SpecEdgeType.References }
        };

        var violations = SpecTreeValidator.ValidateTypedEdges(edges, parentOf);

        Assert.Single(violations);
        Assert.Contains("cycle", violations[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DetectConditionalSplitProposals_BranchingDiscriminator_ReturnsProposal()
    {
        var content = "# Node\n\n## Routing rule\n\n- if (rail == \"card\") use child intent payments/card\n- else use child intent payments/bank-transfer\n";

        var proposals = SpecTreeValidator.DetectConditionalSplitProposals(content, maxConditionalDepth: null);

        Assert.NotEmpty(proposals);
    }

    [Fact]
    public void DetectConditionalSplitProposals_PlainProse_ReturnsNone()
    {
        var content = "# Node\n\nThis node describes a simple flow with no branching.\n";

        var proposals = SpecTreeValidator.DetectConditionalSplitProposals(content, maxConditionalDepth: null);

        Assert.Empty(proposals);
    }

    [Fact]
    public void FindPolicyFiles_FindsRegoFiles()
    {
        var dir = Path.Combine(Path.GetTempPath(), "spectree-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "tree.policy.rego"), "package spectree");
            File.WriteAllText(Path.Combine(dir, "notes.md"), "not a policy");

            var found = SpecTreeValidator.FindPolicyFiles(dir);

            Assert.Single(found);
            Assert.EndsWith("tree.policy.rego", found[0]);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void EvaluateRegoPolicy_WithoutOpa_ReturnsNotEvaluated()
    {
        var (evaluated, output) = SpecTreeValidator.EvaluateRegoPolicy("/nonexistent/x.policy.rego", "{}");

        Assert.False(evaluated);
        Assert.NotEmpty(output);
    }
}