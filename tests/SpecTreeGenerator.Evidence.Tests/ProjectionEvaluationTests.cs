using SpecTreeGenerator.Evidence;

using static SpecTreeGenerator.Evidence.Tests.EvidenceFixture;

namespace SpecTreeGenerator.Evidence.Tests;

/// <summary>Facet evaluation and projection fixtures per TDS-0002 sections 5.2, 8 and 10.2.</summary>
public sealed class ProjectionEvaluationTests
{
    private static readonly string[] IntentSeatApprovers = { "intent-seat" };
    private static readonly string[] SomeoneElseApprovers = { "someone-else" };
    private static readonly string[] BoundAddIntentHashes = { "sha256:" + EvidenceFixture.AddIntentHash };
    private static readonly string[] UnboundHashes = { "sha256:" + EvidenceHashing.Sha256Hex("unbound") };

    private static void AssertReason(IReadOnlyList<string> reasons, string fragment)
    {
        Assert.Contains(reasons, reason => reason.Contains(fragment, StringComparison.Ordinal));
    }

    [Fact]
    public void GreenWorld_AddObligation_HasCurrentProofClaim()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId);
        Assert.Equal(SemanticState.Approved, projection.SemanticState);
        Assert.Equal(ValidationFacet.Validated, projection.Validation);
        Assert.Equal(VerificationFacet.Proved, projection.Verification);
        Assert.Equal(FreshnessFacet.Current, projection.Freshness);
        Assert.True(projection.CurrentProofClaim);
        Assert.Empty(projection.BlockingReasons);
        Assert.Empty(projection.StaleReasons);
    }

    [Fact]
    public void GreenWorld_SubObligation_IsNotBlockedByCurrentDependency()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.SubObligationId);
        Assert.Equal(VerificationFacet.Proved, projection.Verification);
        Assert.Equal(FreshnessFacet.Current, projection.Freshness);
        Assert.True(projection.CurrentProofClaim);
        Assert.Empty(projection.BlockingReasons);
    }

    [Fact]
    public void ApprovalPrUnmerged_LeavesCandidate()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Approvals = EvidenceFixture.Approvals(decisions => decisions["101"] = new ApprovalDecision(true, false, IntentSeatApprovers, BoundAddIntentHashes)));
        Assert.Equal(SemanticState.Candidate, projection.SemanticState);
        Assert.False(projection.CurrentProofClaim);
        AssertReason(projection.BlockingReasons, "approval PR '101' is not merged");
    }

    [Fact]
    public void ApprovalPrUnknown_LeavesCandidate()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Approvals = EvidenceFixture.Approvals(decisions => decisions.Remove("101")));
        Assert.Equal(SemanticState.Candidate, projection.SemanticState);
        Assert.False(projection.CurrentProofClaim);
        AssertReason(projection.BlockingReasons, "unknown to the approval authority");
    }

    [Fact]
    public void ApprovalActorMismatch_LeavesCandidate()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Approvals = EvidenceFixture.Approvals(decisions => decisions["101"] = new ApprovalDecision(true, true, SomeoneElseApprovers, BoundAddIntentHashes)));
        Assert.Equal(SemanticState.Candidate, projection.SemanticState);
        AssertReason(projection.BlockingReasons, "was not approved by actor 'intent-seat'");
    }

    [Fact]
    public void ApprovalArtifactHashUnbound_LeavesCandidate()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Approvals = EvidenceFixture.Approvals(decisions => decisions["101"] = new ApprovalDecision(true, true, IntentSeatApprovers, UnboundHashes)));
        Assert.Equal(SemanticState.Candidate, projection.SemanticState);
        AssertReason(projection.BlockingReasons, "does not bind artifact hash");
    }

    [Fact]
    public void MissingIntentArtifact_IsInvalid()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts.Remove("intent/add.ai")));
        Assert.Equal(ValidationFacet.Invalid, projection.Validation);
        Assert.False(projection.CurrentProofClaim);
        AssertReason(projection.BlockingReasons, "artifact 'intent/add.ai' is missing");
    }

    [Fact]
    public void ChangedIntentArtifact_IsStaleButStillVerified()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["intent/add.ai"] = "intent-add-body-drifted"));
        Assert.Equal(ValidationFacet.Validated, projection.Validation);
        Assert.Equal(VerificationFacet.Proved, projection.Verification);
        Assert.Equal(FreshnessFacet.Stale, projection.Freshness);
        Assert.False(projection.CurrentProofClaim);
        AssertReason(projection.StaleReasons, "artifact 'intent/add.ai' changed since binding");
    }

    [Fact]
    public void ChangedContractArtifact_IsStale()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["contracts/add.contract"] = "contract-add-body-drifted"));
        Assert.Equal(FreshnessFacet.Stale, projection.Freshness);
        AssertReason(projection.StaleReasons, "artifact 'contracts/add.contract' changed since binding");
    }

    [Fact]
    public void ChangedTestArtifact_IsStale()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["tests/add.test"] = "test-add-body-drifted"));
        Assert.Equal(FreshnessFacet.Stale, projection.Freshness);
        AssertReason(projection.StaleReasons, "artifact 'tests/add.test' changed since binding");
    }

    [Fact]
    public void ChangedImplementationArtifact_IsStale()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["src/Add.cs"] = "impl-add-body-drifted"));
        Assert.Equal(FreshnessFacet.Stale, projection.Freshness);
        AssertReason(projection.StaleReasons, "artifact 'src/Add.cs' changed since binding");
    }

    [Fact]
    public void RequestedCommitDiffers_IsStale()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.RequestedCommit = EvidenceFixture.OtherCommit);
        Assert.Equal(FreshnessFacet.Stale, projection.Freshness);
        AssertReason(projection.StaleReasons, "requested commit");
        Assert.Equal(EvidenceFixture.OtherCommit, projection.RequestedCommit);
    }

    [Fact]
    public void ImplementationCommitMismatch_IsInvalid()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { ImplCommit = EvidenceFixture.OtherCommit },
        });
        Assert.Equal(ValidationFacet.Invalid, projection.Validation);
        AssertReason(projection.BlockingReasons, "does not match manifest commit");
    }

    [Fact]
    public void AbsentReceipt_IsNotRun()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { ReceiptNone = true },
        });
        Assert.Equal(VerificationFacet.NotRun, projection.Verification);
        Assert.Equal(ValidationFacet.Validated, projection.Validation);
        Assert.Equal(SemanticState.Approved, projection.SemanticState);
        Assert.False(projection.CurrentProofClaim);
        AssertReason(projection.BlockingReasons, "no usable verification receipt");
    }

    [Fact]
    public void MissingReceiptArtifact_IsInvalidAndError()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts.Remove("receipts/add-receipt.json")));
        Assert.Equal(ValidationFacet.Invalid, projection.Validation);
        Assert.Equal(VerificationFacet.Error, projection.Verification);
        AssertReason(projection.BlockingReasons, "receipt artifact 'receipts/add-receipt.json' is missing");
    }

    [Fact]
    public void DriftedReceiptBytes_AreStaleAndError()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, new ReceiptOptions { Verdict = ReceiptVerdict.Refuted }).Json));
        Assert.Equal(VerificationFacet.Error, projection.Verification);
        Assert.Equal(FreshnessFacet.Stale, projection.Freshness);
        AssertReason(projection.StaleReasons, "receipt bytes at 'receipts/add-receipt.json' changed since binding");
        AssertReason(projection.BlockingReasons, "receipt binding no longer matches the receipt bytes");
    }

    [Fact]
    public void TamperedReceiptIntegrity_IsInvalidAndError()
    {
        ReceiptOptions receiptOptions = new() { ReceiptHashOverride = "sha256:" + new string('f', 64) };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(ValidationFacet.Invalid, projection.Validation);
        Assert.Equal(VerificationFacet.Error, projection.Verification);
        AssertReason(projection.BlockingReasons, "receipt integrity hash mismatch");
    }

    [Fact]
    public void ReceiptObligationMismatch_IsInvalidAndError()
    {
        ReceiptOptions receiptOptions = new() { ObligationId = EvidenceFixture.SubObligationId };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(ValidationFacet.Invalid, projection.Validation);
        Assert.Equal(VerificationFacet.Error, projection.Verification);
        AssertReason(projection.BlockingReasons, "receipt names obligation 'OBL-CALC-SUB'");
    }

    [Fact]
    public void ReceiptRunMismatch_IsInvalidAndError()
    {
        ReceiptOptions receiptOptions = new() { RunId = "9002" };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(ValidationFacet.Invalid, projection.Validation);
        Assert.Equal(VerificationFacet.Error, projection.Verification);
        AssertReason(projection.BlockingReasons, "receipt CI identity does not match");
    }

    [Fact]
    public void ReceiptTestsHashMismatch_IsInvalidAndError()
    {
        ReceiptOptions receiptOptions = new() { TestsSha256 = EvidenceHashing.Sha256Hex("wrong-tests-aggregate") };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(ValidationFacet.Invalid, projection.Validation);
        Assert.Equal(VerificationFacet.Error, projection.Verification);
        AssertReason(projection.BlockingReasons, "receipt tests hash does not match");
    }

    [Fact]
    public void ChangedVerifier_IsStaleButStillVerified()
    {
        ReceiptOptions receiptOptions = new() { BackendVersion = "9.9.9" };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(VerificationFacet.Proved, projection.Verification);
        Assert.Equal(FreshnessFacet.Stale, projection.Freshness);
        AssertReason(projection.StaleReasons, "verifier changed since receipt binding");
    }

    [Fact]
    public void CiRunUnknown_IsInvalidAndError()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.CiRuns = EvidenceFixture.CiRuns(decisions => decisions.Remove("github:9001")));
        Assert.Equal(ValidationFacet.Invalid, projection.Validation);
        Assert.Equal(VerificationFacet.Error, projection.Verification);
        AssertReason(projection.BlockingReasons, "unknown to the CI run authority");
    }

    [Fact]
    public void CiAttemptMismatch_IsInvalidAndError()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, configureOptions: options =>
            options.CiRuns = EvidenceFixture.CiRuns(decisions => decisions["github:9001"] = new CiRunDecision(true, true, "2", EvidenceFixture.ManifestCommit)));
        Assert.Equal(ValidationFacet.Invalid, projection.Validation);
        Assert.Equal(VerificationFacet.Error, projection.Verification);
        AssertReason(projection.BlockingReasons, "CI run attempt mismatch");
    }

    [Fact]
    public void RefutedVerdict_BlocksClaim()
    {
        ReceiptOptions receiptOptions = new() { Verdict = ReceiptVerdict.Refuted };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(VerificationFacet.Refuted, projection.Verification);
        Assert.Equal(ValidationFacet.Validated, projection.Validation);
        Assert.False(projection.CurrentProofClaim);
        AssertReason(projection.BlockingReasons, "verification verdict is refuted");
    }

    [Fact]
    public void InconclusiveVerdict_BlocksClaim()
    {
        ReceiptOptions receiptOptions = new() { Verdict = ReceiptVerdict.Inconclusive };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(VerificationFacet.Inconclusive, projection.Verification);
        AssertReason(projection.BlockingReasons, "verification verdict is inconclusive");
    }

    [Fact]
    public void ErrorVerdict_BlocksClaim()
    {
        ReceiptOptions receiptOptions = new() { Verdict = ReceiptVerdict.Error };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.AddObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(VerificationFacet.Error, projection.Verification);
        AssertReason(projection.BlockingReasons, "verification verdict is error");
    }

    [Fact]
    public void RefutedDependency_BlocksDependentClaim()
    {
        ReceiptOptions receiptOptions = new() { Verdict = ReceiptVerdict.Refuted };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.SubObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = receiptOptions },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, receiptOptions).Json));
        Assert.Equal(VerificationFacet.Proved, projection.Verification);
        Assert.Equal(FreshnessFacet.Current, projection.Freshness);
        Assert.False(projection.CurrentProofClaim);
        AssertReason(projection.BlockingReasons, "required dependency 'OBL-CALC-ADD' evidence is refuted");
    }

    [Fact]
    public void StaleDependency_BlocksDependentClaim()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.SubObligationId, configureOptions: options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts => artifacts["intent/add.ai"] = "intent-add-body-drifted"));
        Assert.False(projection.CurrentProofClaim);
        AssertReason(projection.BlockingReasons, "required dependency 'OBL-CALC-ADD' proof is stale");
    }

    [Fact]
    public void InvalidDependency_BlocksDependentClaim()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.SubObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { ImplCommit = EvidenceFixture.OtherCommit },
        });
        Assert.False(projection.CurrentProofClaim);
        AssertReason(projection.BlockingReasons, "required dependency 'OBL-CALC-ADD' record is invalid");
    }

    [Fact]
    public void NotRunDependency_DoesNotBlockDependentClaim()
    {
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.SubObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { ReceiptNone = true },
        });
        Assert.Equal(VerificationFacet.Proved, projection.Verification);
        Assert.True(projection.CurrentProofClaim);
        Assert.DoesNotContain(projection.BlockingReasons, reason => reason.Contains("OBL-CALC-ADD", StringComparison.Ordinal));
    }

    [Fact]
    public void TrustedInputReference_SuppliesNoProof()
    {
        ReceiptOptions refutedReceipt = new() { Verdict = ReceiptVerdict.Refuted };
        ReceiptOptions subReceipt = new() { DependencySha256 = EvidenceFixture.EmptyAggregateHash };
        EvidenceProjection projection = EvidenceFixture.EvaluateSingle(EvidenceFixture.SubObligationId, new ManifestOptions
        {
            AddObligation = new ObligationOptions { Receipt = refutedReceipt },
            SubObligation = new ObligationOptions { DependsOn = Array.Empty<string>(), Receipt = subReceipt },
            Edge = new EdgeOptions { ReferenceKind = "trusted-input" },
        }, options =>
            options.Artifacts = EvidenceFixture.Artifacts(artifacts =>
            {
                artifacts["receipts/add-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.AddObligationId, refutedReceipt).Json;
                artifacts["receipts/sub-receipt.json"] = EvidenceFixture.BuildReceipt(EvidenceFixture.SubObligationId, subReceipt).Json;
            }));
        Assert.Equal(VerificationFacet.Proved, projection.Verification);
        Assert.True(projection.CurrentProofClaim);
        Assert.DoesNotContain(projection.BlockingReasons, reason => reason.Contains("required dependency", StringComparison.Ordinal));
    }
}