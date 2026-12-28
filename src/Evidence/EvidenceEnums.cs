namespace SpecTreeGenerator.Evidence;

/// <summary>Typed hierarchy edge direction per TDS-0002 section 8.</summary>
public enum EdgeType
{
    Inherits,
    Composes,
    References,
}

/// <summary>Proof effect of a references edge per TDS-0002 section 8.</summary>
public enum ReferenceKind
{
    Informational,
    Dependency,
    TrustedInput,
}

/// <summary>Historical verifier verdict carried by a CI receipt per TDS-0002 section 9.2.</summary>
public enum ReceiptVerdict
{
    Proved,
    Refuted,
    Inconclusive,
    Error,
}

/// <summary>Semantic evidence facet per TDS-0002 section 5.2.</summary>
public enum SemanticState
{
    Candidate,
    Approved,
}

/// <summary>Validation evidence facet per TDS-0002 section 5.2.</summary>
public enum ValidationFacet
{
    Invalid,
    Validated,
}

/// <summary>Verification evidence facet per TDS-0002 section 5.2.</summary>
public enum VerificationFacet
{
    NotRun,
    Proved,
    Refuted,
    Inconclusive,
    Error,
}

/// <summary>Freshness evidence facet per TDS-0002 section 5.2.</summary>
public enum FreshnessFacet
{
    Current,
    Stale,
}

/// <summary>Consumer-scoped trust facet per TDS-0002 section 5.2.</summary>
public enum TrustFacet
{
    NotEvaluated,
    Untrusted,
    Trusted,
}