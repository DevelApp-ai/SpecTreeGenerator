namespace SpecTreeGenerator.Evidence;

/// <summary>Authoritative Intent Seat approval record for one PR.</summary>
public sealed record ApprovalDecision(
    bool Exists,
    bool Merged,
    IReadOnlyList<string> Approvers,
    IReadOnlyList<string> BoundArtifactHashes);

/// <summary>Authority that resolves Intent Seat and trust approval PRs; never the manifest itself.</summary>
public interface IApprovalAuthority
{
    /// <summary>Returns the authoritative decision for a PR number; unknown PRs fail closed.</summary>
    ApprovalDecision GetApproval(string prNumber);
}

/// <summary>Authoritative CI run identity record.</summary>
public sealed record CiRunDecision(bool Exists, bool Success, string RunAttempt, string HeadCommit);

/// <summary>Authority that resolves CI run identity; never the manifest itself.</summary>
public interface ICiRunAuthority
{
    /// <summary>Returns the authoritative decision for a CI run; unknown runs fail closed.</summary>
    CiRunDecision GetRun(string provider, string runId);
}

/// <summary>Artifact content at a requested commit, by path.</summary>
public interface IArtifactSource
{
    /// <summary>Returns artifact text, or null when the artifact does not exist.</summary>
    string? GetArtifactText(string path);
}

/// <summary>In-memory artifact source for deterministic validation and tests.</summary>
public sealed class InMemoryArtifactSource : IArtifactSource
{
    private readonly Dictionary<string, string> artifacts;

    public InMemoryArtifactSource()
    {
        this.artifacts = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    public InMemoryArtifactSource(IReadOnlyDictionary<string, string> artifacts)
    {
        this.artifacts = new Dictionary<string, string>(artifacts, StringComparer.Ordinal);
    }

    public string? GetArtifactText(string path)
    {
        if (this.artifacts.TryGetValue(path, out string? text))
        {
            return text;
        }

        return null;
    }
}

/// <summary>Static approval authority backed by an explicit PR decision table.</summary>
public sealed class StaticApprovalAuthority : IApprovalAuthority
{
    private readonly Dictionary<string, ApprovalDecision> decisions;
    private readonly bool allMerged;

    /// <summary>Authority that treats every PR as merged and approved by any actor; for tests only.</summary>
    public static StaticApprovalAuthority AllMerged { get; } = new StaticApprovalAuthority(true, new Dictionary<string, ApprovalDecision>());

    public StaticApprovalAuthority(IReadOnlyDictionary<string, ApprovalDecision> decisions)
        : this(false, decisions)
    {
    }

    private StaticApprovalAuthority(bool allMerged, IReadOnlyDictionary<string, ApprovalDecision> decisions)
    {
        this.allMerged = allMerged;
        this.decisions = new Dictionary<string, ApprovalDecision>(decisions, StringComparer.Ordinal);
    }

    public ApprovalDecision GetApproval(string prNumber)
    {
        if (this.allMerged)
        {
            return new ApprovalDecision(true, true, Array.Empty<string>(), Array.Empty<string>());
        }

        if (this.decisions.TryGetValue(prNumber, out ApprovalDecision? decision))
        {
            return decision;
        }

        return new ApprovalDecision(false, false, Array.Empty<string>(), Array.Empty<string>());
    }
}

/// <summary>Static CI run authority backed by an explicit run decision table.</summary>
public sealed class StaticCiRunAuthority : ICiRunAuthority
{
    private readonly Dictionary<string, CiRunDecision> decisions;
    private readonly bool allValid;
    private readonly string forcedAttempt;

    /// <summary>Authority that treats every run as valid at attempt 1; for tests only.</summary>
    public static StaticCiRunAuthority AllValid { get; } = new StaticCiRunAuthority(true, string.Empty, new Dictionary<string, CiRunDecision>());

    /// <summary>Authority that reports attempt 2 for every known run; for mismatch tests.</summary>
    public static StaticCiRunAuthority AttemptMismatch { get; } = new StaticCiRunAuthority(false, "2", new Dictionary<string, CiRunDecision>());

    public StaticCiRunAuthority(IReadOnlyDictionary<string, CiRunDecision> decisions)
        : this(false, string.Empty, decisions)
    {
    }

    private StaticCiRunAuthority(bool allValid, string forcedAttempt, IReadOnlyDictionary<string, CiRunDecision> decisions)
    {
        this.allValid = allValid;
        this.forcedAttempt = forcedAttempt;
        this.decisions = new Dictionary<string, CiRunDecision>(decisions, StringComparer.Ordinal);
    }

    public CiRunDecision GetRun(string provider, string runId)
    {
        if (this.allValid)
        {
            return new CiRunDecision(true, true, "1", string.Empty);
        }

        if (this.decisions.TryGetValue(provider + ":" + runId, out CiRunDecision? decision))
        {
            string attempt = this.forcedAttempt.Length > 0 ? this.forcedAttempt : decision.RunAttempt;
            return new CiRunDecision(decision.Exists, decision.Success, attempt, decision.HeadCommit);
        }

        return new CiRunDecision(false, false, string.Empty, string.Empty);
    }
}

/// <summary>Authority, artifact and evaluation inputs for deterministic evidence evaluation.</summary>
public sealed class EvidenceValidatorOptions
{
    /// <summary>Approval PR authority; deny-by-default when not replaced.</summary>
    public IApprovalAuthority Approvals { get; set; } = new StaticApprovalAuthority(new Dictionary<string, ApprovalDecision>());

    /// <summary>CI run authority; deny-by-default when not replaced.</summary>
    public ICiRunAuthority CiRuns { get; set; } = new StaticCiRunAuthority(new Dictionary<string, CiRunDecision>());

    /// <summary>Artifact source at the requested commit; empty by default.</summary>
    public IArtifactSource Artifacts { get; set; } = new InMemoryArtifactSource();

    /// <summary>Requested commit; null means the manifest's own commit.</summary>
    public string? RequestedCommit { get; set; }

    /// <summary>Consumer for trust evaluation; null means trust is not evaluated.</summary>
    public string? Consumer { get; set; }

    /// <summary>Evaluation date for trust currency; missing means trust fails closed.</summary>
    public DateOnly? EvaluationDate { get; set; }
}