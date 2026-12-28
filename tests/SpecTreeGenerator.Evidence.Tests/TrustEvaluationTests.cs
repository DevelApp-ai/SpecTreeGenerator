using SpecTreeGenerator.Evidence;

using static SpecTreeGenerator.Evidence.Tests.EvidenceFixture;

namespace SpecTreeGenerator.Evidence.Tests;

/// <summary>Consumer-scoped trust fixtures per TDS-0002 sections 5.2 and 8.</summary>
public sealed class TrustEvaluationTests
{
    private static readonly string[] LarsbuchApprovers = { "larsbuch" };
    private static readonly string[] BoundAddContractHashes = { "sha256:" + EvidenceFixture.AddContractHash };
    private static readonly string[] UnboundHashes = { "sha256:" + EvidenceHashing.Sha256Hex("unbound") };

    private static void AssertReason(IReadOnlyList<string> reasons, string fragment)
    {
        Assert.Contains(reasons, reason => reason.Contains(fragment, StringComparison.Ordinal));
    }

    [Fact]
    public void WithoutConsumer_TrustIsNotEvaluated()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Consumer = null);
        Assert.Equal(TrustFacet.NotEvaluated, projection.Trust);
        Assert.Empty(projection.TrustGapReasons);
        Assert.Empty(projection.TrustedAssumptions);
    }

    [Fact]
    public void CoveredAssumption_IsTrusted()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId);
        Assert.Equal(TrustFacet.Trusted, projection.Trust);
        Assert.Single(projection.TrustedAssumptions);
        Assert.Equal(EvidenceFixture.AddAssumptionId, projection.TrustedAssumptions[0]);
        Assert.Empty(projection.TrustGapReasons);
    }

    [Fact]
    public void UncoveredAssumption_IsUntrusted()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddTrust = new TrustOptions { AssumptionIds = Array.Empty<string>() },
        });
        Assert.Equal(TrustFacet.Untrusted, projection.Trust);
        AssertReason(projection.TrustGapReasons, "has no current trusted decision");
    }

    [Fact]
    public void ExpiredDecision_IsUntrusted()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddTrust = new TrustOptions { ReviewAfter = "2026-12-01" },
        });
        Assert.Equal(TrustFacet.Untrusted, projection.Trust);
        AssertReason(projection.TrustGapReasons, "expired on '2026-12-01'");
    }

    [Fact]
    public void FutureReviewAfter_IsTrusted()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddTrust = new TrustOptions { ReviewAfter = "2027-06-01" },
        });
        Assert.Equal(TrustFacet.Trusted, projection.Trust);
        Assert.Empty(projection.TrustGapReasons);
    }

    [Fact]
    public void NullReviewAfter_IsTrusted()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddTrust = new TrustOptions { ReviewAfterNull = true },
        });
        Assert.Equal(TrustFacet.Trusted, projection.Trust);
        Assert.Empty(projection.TrustGapReasons);
    }

    [Fact]
    public void UnmergedTrustApprovalPr_IsUntrusted()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Approvals = EvidenceFixture.Approvals(decisions => decisions["201"] = new ApprovalDecision(true, false, LarsbuchApprovers, BoundAddContractHashes)));
        Assert.Equal(TrustFacet.Untrusted, projection.Trust);
        AssertReason(projection.TrustGapReasons, "approval PR '201' is not merged");
    }

    [Fact]
    public void MissingEvaluationDate_FailsClosed()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.EvaluationDate = null);
        Assert.Equal(TrustFacet.Untrusted, projection.Trust);
        AssertReason(projection.TrustGapReasons, "evaluation date missing");
    }

    [Fact]
    public void NoAssumptions_IsTrustedVacuously()
    {
        ReceiptOptions receiptOptions = new() { AssumptionIds = Array.Empty<string>() };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { AssumptionIds = Array.Empty<string>(), Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(TrustFacet.Trusted, projection.Trust);
        Assert.Empty(projection.TrustedAssumptions);
        Assert.Empty(projection.TrustGapReasons);
    }

    [Fact]
    public void UnboundArtifactHash_IsUntrusted()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddTrust = new TrustOptions { BoundArtifactHashes = UnboundHashes },
        });
        Assert.Equal(TrustFacet.Untrusted, projection.Trust);
        AssertReason(projection.TrustGapReasons, "does not bind assumption source artifact hash");
    }

    [Fact]
    public void OtherConsumer_IsUntrusted()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddTrust = new TrustOptions { Consumer = "other-consumer" },
        });
        Assert.Equal(TrustFacet.Untrusted, projection.Trust);
        AssertReason(projection.TrustGapReasons, "has no current trusted decision");
    }

    [Fact]
    public void Trusted_DoesNotUpgradeRefutedEvidence()
    {
        ReceiptOptions receiptOptions = new() { Verdict = ReceiptVerdict.Refuted };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(TrustFacet.Trusted, projection.Trust);
        Assert.Equal(VerificationFacet.Refuted, projection.Verification);
        Assert.False(projection.CurrentProofClaim);
    }

    [Fact]
    public void ExpiredTrust_DoesNotRewriteProofFacets()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddTrust = new TrustOptions { ReviewAfter = "2026-12-01" },
        });
        Assert.Equal(TrustFacet.Untrusted, projection.Trust);
        Assert.Equal(VerificationFacet.Proved, projection.Verification);
        Assert.Equal(FreshnessFacet.Current, projection.Freshness);
        Assert.True(projection.CurrentProofClaim);
        AssertReason(projection.TrustGapReasons, "expired");
        Assert.DoesNotContain(projection.StaleReasons, reason => reason.Contains("trust", StringComparison.Ordinal));
    }
}