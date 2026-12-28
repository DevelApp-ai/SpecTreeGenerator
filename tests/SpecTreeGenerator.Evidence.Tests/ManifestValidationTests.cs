using SpecTreeGenerator.Evidence;

using static SpecTreeGenerator.Evidence.Tests.EvidenceFixture;

namespace SpecTreeGenerator.Evidence.Tests;

/// <summary>Parser and structural validation fixtures per TDS-0002 section 7.3.</summary>
public sealed class ManifestValidationTests
{
    private static readonly string[] DuplicatedDependsOn = { EvidenceFixture.AddObligationId, EvidenceFixture.AddObligationId };
    private static readonly string[] UnknownDependency = { "OBL-NOPE" };
    private static readonly string[] UnknownAssumption = { "ASM-NOPE" };
    private static readonly string[] SubDependency = { EvidenceFixture.SubObligationId };

    [Fact]
    public void ValidManifest_ParsesAndValidates()
    {
        ManifestParseResult parsed = ManifestParser.Parse(EvidenceFixture.ManifestJson());
        Assert.True(parsed.Success, string.Join("; ", parsed.Errors));
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(parsed.Manifest!);
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Equal(2, parsed.Manifest!.Obligations.Count);
        Assert.Single(parsed.Manifest!.HierarchyObligations);
        Assert.Equal(2, parsed.Manifest!.Assumptions.Count);
        Assert.Equal(2, parsed.Manifest!.TrustDecisions.Count);
    }

    [Fact]
    public void WrongSchemaVersion_IsRejected()
    {
        ManifestParseResult parsed = ManifestParser.Parse(EvidenceFixture.ManifestJson(new ManifestOptions { SchemaVersion = "h6pe/v2" }));
        Assert.False(parsed.Success);
        Assert.Contains(parsed.Errors, error => error.Contains("h6pe/v1", StringComparison.Ordinal));
    }

    [Fact]
    public void MalformedJson_IsRejected()
    {
        ManifestParseResult parsed = ManifestParser.Parse("{ not json");
        Assert.False(parsed.Success);
        Assert.Contains(parsed.Errors, error => error.Contains("not valid JSON", StringComparison.Ordinal));
    }

    [Fact]
    public void SelfAssertedFacetOnObligation_IsRejected()
    {
        ManifestParseResult parsed = ManifestParser.Parse(EvidenceFixture.ManifestJson(new ManifestOptions
        {
            AddObligation = new ObligationOptions { ExtraProperty = "\"proved\": true" },
        }));
        Assert.False(parsed.Success);
        Assert.Contains(parsed.Errors, error => error.Contains("self-asserted evidence facet rejected: 'proved'", StringComparison.Ordinal));
    }

    [Fact]
    public void SelfAssertedFacetAtRoot_IsRejected()
    {
        ManifestParseResult parsed = ManifestParser.Parse(EvidenceFixture.ManifestJson(new ManifestOptions
        {
            ExtraRootProperty = "\"currentProofClaim\": true",
        }));
        Assert.False(parsed.Success);
        Assert.Contains(parsed.Errors, error => error.Contains("self-asserted evidence facet rejected: 'currentProofClaim'", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownRootProperty_IsRejected()
    {
        ManifestParseResult parsed = ManifestParser.Parse(EvidenceFixture.ManifestJson(new ManifestOptions
        {
            ExtraRootProperty = "\"unexpected\": 1",
        }));
        Assert.False(parsed.Success);
        Assert.Contains(parsed.Errors, error => error.Contains("unknown property 'unexpected'", StringComparison.Ordinal));
    }

    [Fact]
    public void MissingObligationProperty_IsRejected()
    {
        ManifestParseResult parsed = ManifestParser.Parse(EvidenceFixture.ManifestJson(new ManifestOptions
        {
            AddObligation = new ObligationOptions { DropProperty = "backend" },
        }));
        Assert.False(parsed.Success);
        Assert.Contains(parsed.Errors, error => error.Contains("backend is required", StringComparison.Ordinal));
    }

    [Fact]
    public void DuplicateObligationIds_AreRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            SubObligation = new ObligationOptions { Id = EvidenceFixture.AddObligationId },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("duplicate obligation id", StringComparison.Ordinal));
    }

    [Fact]
    public void DuplicateAssumptionIds_AreRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            AddAssumption = new AssumptionOptions { Id = EvidenceFixture.SubAssumptionId },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("duplicate assumption id", StringComparison.Ordinal));
    }

    [Fact]
    public void DuplicateDependsOnEntries_AreRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            SubObligation = new ObligationOptions { DependsOn = DuplicatedDependsOn },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("duplicate entries", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownDependencyReference_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            SubObligation = new ObligationOptions { DependsOn = UnknownDependency },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("unknown dependency obligation 'OBL-NOPE'", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownAssumptionReference_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            AddObligation = new ObligationOptions { AssumptionIds = UnknownAssumption },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("unknown assumption 'ASM-NOPE'", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownEdgeObligation_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            Edge = new EdgeOptions { ObligationId = "OBL-NOPE" },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("unknown obligation 'OBL-NOPE'", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownTrustAssumptionReference_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            AddTrust = new TrustOptions { AssumptionIds = UnknownAssumption },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("trust decision", StringComparison.Ordinal) && error.Contains("ASM-NOPE", StringComparison.Ordinal));
    }

    [Fact]
    public void DependencyCycle_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            AddObligation = new ObligationOptions { DependsOn = SubDependency },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("dependency cycle", StringComparison.Ordinal));
    }

    [Fact]
    public void InheritsEdgeWithReferenceKind_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            Edge = new EdgeOptions { Type = "inherits", ReferenceKind = "dependency" },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("must not declare referenceKind", StringComparison.Ordinal));
    }

    [Fact]
    public void ReferencesEdgeWithoutReferenceKind_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            Edge = new EdgeOptions { ReferenceKindNull = true },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("must declare referenceKind", StringComparison.Ordinal));
    }

    [Fact]
    public void InformationalReference_IsAccepted()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            Edge = new EdgeOptions { ReferenceKind = "informational" },
        }));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    [Fact]
    public void DischargeProxy_UndischargedRequiredObligation_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            SubObligation = new ObligationOptions { DependsOn = Array.Empty<string>() },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("does not list it in dependsOnObligationIds", StringComparison.Ordinal));
    }

    [Fact]
    public void MalformedSha256Binding_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            AddObligation = new ObligationOptions { IntentSha256 = "not-a-hash" },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("intent.sha256 is not a valid sha-256 hash", StringComparison.Ordinal));
    }

    [Fact]
    public void MalformedImplementationCommit_IsRejected()
    {
        ManifestValidationResult result = EvidenceValidator.ValidateManifest(EvidenceFixture.Manifest(new ManifestOptions
        {
            AddObligation = new ObligationOptions { ImplCommit = "abc" },
        }));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("commit is not a full commit SHA", StringComparison.Ordinal));
    }
}