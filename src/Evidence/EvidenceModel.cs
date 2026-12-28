namespace SpecTreeGenerator.Evidence;

/// <summary>Well-known pilot paths for evidence artifacts (TDS-0002 section 7.1).</summary>
public static class EvidenceManifestPaths
{
    /// <summary>Versioned evidence manifest path at the SpecTree root; confirmed for M1 by Lars Buch on 2026-12-28.</summary>
    public const string DefaultManifestPath = "spectree.evidence.json";
}

/// <summary>SpecTree provenance binding for a manifest.</summary>
public sealed record SpecTreeBinding(string Commit, string RootHash);

/// <summary>Intent Seat approval reference for a semantic artifact.</summary>
public sealed record ApprovalReference(string Pr, string Actor);

/// <summary>Approved natural-language intent binding.</summary>
public sealed record IntentBinding(string Path, string Sha256, ApprovalReference Approval);

/// <summary>Formal contract binding with its Intent Seat approval reference.</summary>
public sealed record ContractBinding(string Path, string Sha256, ApprovalReference Approval);

/// <summary>Natural-language test intent binding with covered contract clauses.</summary>
public sealed record TestBinding(string Path, string Sha256, IReadOnlyList<string> Covers);

/// <summary>Implementation artifact binding at an exact commit.</summary>
public sealed record ImplementationBinding(string Path, string Commit, string Sha256);

/// <summary>Pinned prover backend identity.</summary>
public sealed record BackendInfo(string Id, string Version, string ImageDigest);

/// <summary>CI run identity for a verification receipt.</summary>
public sealed record CiReference(string Provider, string RunId, string RunAttempt, string CheckRunId);

/// <summary>Receipt artifact reference bound by byte hash.</summary>
public sealed record ReceiptReference(string Path, string Sha256);

/// <summary>Hierarchy edge declaration per TDS-0002 section 8.</summary>
public sealed record HierarchyEdge(
    string Id,
    EdgeType Type,
    string SourceNodeId,
    string TargetNodeId,
    string ObligationId,
    IReadOnlyList<string> RequiredObligationIds,
    IReadOnlyList<string> InteractionObligationIds,
    ReferenceKind? ReferenceKind);

/// <summary>Artifact source of an explicit assumption.</summary>
public sealed record AssumptionSource(string ArtifactPath, string Sha256);

/// <summary>Explicit residual assumption per TDS-0002 section 7.2.</summary>
public sealed record AssumptionRecord(string Id, string Statement, AssumptionSource Source);

/// <summary>Separate consumer-scoped human trust decision per TDS-0002 section 7.2.</summary>
public sealed record TrustDecision(
    string Id,
    IReadOnlyList<string> AssumptionIds,
    string Consumer,
    IReadOnlyList<string> ObligationIds,
    string ApprovedBy,
    string ApprovalPr,
    IReadOnlyList<string> BoundArtifactHashes,
    DateOnly? ReviewAfter);

/// <summary>Single proof obligation with its full binding set.</summary>
public sealed record Obligation(
    string Id,
    string NodeId,
    IntentBinding Intent,
    ContractBinding Contract,
    IReadOnlyList<TestBinding> Tests,
    IReadOnlyList<ImplementationBinding> Implementation,
    BackendInfo Backend,
    CiReference Ci,
    ReceiptReference? Receipt,
    IReadOnlyList<string> AssumptionIds,
    IReadOnlyList<string> DependsOnObligationIds);

/// <summary>Versioned evidence manifest per TDS-0002 section 7.2.</summary>
public sealed record EvidenceManifest(
    string SchemaVersion,
    string Repository,
    string Commit,
    SpecTreeBinding SpecTree,
    IReadOnlyList<Obligation> Obligations,
    IReadOnlyList<HierarchyEdge> HierarchyObligations,
    IReadOnlyList<AssumptionRecord> Assumptions,
    IReadOnlyList<TrustDecision> TrustDecisions);

/// <summary>Derived read-only evidence projection per TDS-0002 section 10.2.</summary>
public sealed record EvidenceProjection(
    string Repository,
    string RequestedCommit,
    string ObligationId,
    SemanticState SemanticState,
    ValidationFacet Validation,
    VerificationFacet Verification,
    FreshnessFacet Freshness,
    TrustFacet Trust,
    bool CurrentProofClaim,
    IReadOnlyList<string> BlockingReasons,
    CiReference Ci,
    BackendInfo Backend,
    string? ReceiptHash,
    IReadOnlyList<string> TrustedAssumptions,
    IReadOnlyList<string> TrustGapReasons,
    IReadOnlyList<string> StaleReasons,
    IReadOnlyList<string> Limitations);

/// <summary>Fail-closed result of parsing an evidence manifest.</summary>
public sealed record ManifestParseResult(EvidenceManifest? Manifest, IReadOnlyList<string> Errors)
{
    /// <summary>True when the manifest parsed successfully.</summary>
    public bool Success => Manifest is not null;
}

/// <summary>Fail-closed result of parsing a verification receipt.</summary>
public sealed record ReceiptParseResult(VerificationReceipt? Receipt, IReadOnlyList<string> Errors)
{
    /// <summary>True when the receipt parsed successfully.</summary>
    public bool Success => Receipt is not null;
}

/// <summary>Structural manifest validation outcome per TDS-0002 section 7.3.</summary>
public sealed record ManifestValidationResult(IReadOnlyList<string> Errors)
{
    /// <summary>True when no structural validation errors were found.</summary>
    public bool IsValid => Errors.Count == 0;
}

/// <summary>Full deterministic evaluation outcome per TDS-0002 section 10.2.</summary>
public sealed record EvidenceEvaluationResult(
    ManifestValidationResult Validation,
    IReadOnlyList<EvidenceProjection> Projections)
{
    /// <summary>True when the manifest passed structural validation.</summary>
    public bool IsValid => Validation.IsValid;
}