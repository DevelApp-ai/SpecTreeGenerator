using SpecTreeGenerator.Evidence;

namespace SpecTreeGenerator.Evidence.Tests;

/// <summary>Deterministic fixture world: two obligations, one dependency edge, explicit assumptions,
/// consumer-scoped trust decisions and authoritative PR/CI/artifact records.</summary>
internal static class EvidenceFixture
{
    public const string Repository = "DevelApp-ai/SpecTreeGenerator";
    public const string AddObligationId = "OBL-CALC-ADD";
    public const string SubObligationId = "OBL-CALC-SUB";
    public const string AddAssumptionId = "ASM-ADD-RANGE";
    public const string SubAssumptionId = "ASM-SUB-UNDERFLOW";
    public const string AddTrustId = "TRUST-PILOT-ADD";
    public const string SubTrustId = "TRUST-PILOT-SUB";
    public const string EdgeId = "EDGE-CALC-SUB-DEP";
    public const string PilotConsumer = "pilot-consumer";

    public static readonly string ManifestCommit = new string('1', 40);
    public static readonly string OtherCommit = new string('3', 40);
    public static readonly string SpecTreeCommit = new string('2', 40);

    public static readonly string AddIntentHash = EvidenceHashing.Sha256Hex("intent-add-body");
    public static readonly string SubIntentHash = EvidenceHashing.Sha256Hex("intent-sub-body");
    public static readonly string AddContractHash = EvidenceHashing.Sha256Hex("contract-add-body");
    public static readonly string SubContractHash = EvidenceHashing.Sha256Hex("contract-sub-body");
    public static readonly string AddTestHash = EvidenceHashing.Sha256Hex("test-add-body");
    public static readonly string SubTestHash = EvidenceHashing.Sha256Hex("test-sub-body");
    public static readonly string AddImplHash = EvidenceHashing.Sha256Hex("impl-add-body");
    public static readonly string SubImplHash = EvidenceHashing.Sha256Hex("impl-sub-body");
    public static readonly string RootHash = "sha256:" + EvidenceHashing.Sha256Hex("spectree-root");
    public static readonly string BackendDigest = "sha256:" + EvidenceHashing.Sha256Hex("pddkit-image");
    public static readonly string ConfigurationHash = "sha256:" + EvidenceHashing.Sha256Hex("pddkit-config");
    public static readonly string VerifierConfigHash = "sha256:" + EvidenceHashing.Sha256Hex("verifier-config");
    public static readonly string OutputDigest = "sha256:" + EvidenceHashing.Sha256Hex("output");
    public static readonly string EmptyAggregateHash = EvidenceHashing.AggregateHash(Array.Empty<string>());

    private static readonly string[] IntentSeatApprovers = { "intent-seat" };
    private static readonly string[] LarsbuchApprovers = { "larsbuch" };
    private static readonly string[] NoneLimitations = { "none" };
    private static readonly string[] BoundAddIntentHashes = { "sha256:" + AddIntentHash };
    private static readonly string[] BoundAddContractHashes = { "sha256:" + AddContractHash };
    private static readonly string[] BoundSubIntentHashes = { "sha256:" + SubIntentHash };
    private static readonly string[] BoundSubContractHashes = { "sha256:" + SubContractHash };

    /// <summary>A serialized receipt plus the sha-256 of its bytes.</summary>
    public sealed record BuiltReceipt(string Json, string Sha256);

    public sealed class ReceiptOptions
    {
        public ReceiptVerdict Verdict { get; set; } = ReceiptVerdict.Proved;

        public string? ObligationId { get; set; }

        public string? Commit { get; set; }

        public string? RunId { get; set; }

        public string? BackendVersion { get; set; }

        public string? IntentSha256 { get; set; }

        public string? TestsSha256 { get; set; }

        public string? DependencySha256 { get; set; }

        public IReadOnlyList<string>? AssumptionIds { get; set; }

        public string? ReceiptHashOverride { get; set; }
    }

    public sealed class ObligationOptions
    {
        public string? Id { get; set; }

        public string? IntentSha256 { get; set; }

        public string? ReceiptSha256 { get; set; }

        public bool ReceiptNone { get; set; }

        public ReceiptOptions? Receipt { get; set; }

        public string? ImplCommit { get; set; }

        public string? ApprovalPr { get; set; }

        public string? ApprovalActor { get; set; }

        public IReadOnlyList<string>? AssumptionIds { get; set; }

        public IReadOnlyList<string>? DependsOn { get; set; }

        public string? ExtraProperty { get; set; }

        public string? DropProperty { get; set; }
    }

    public sealed class EdgeOptions
    {
        public string? Id { get; set; }

        public string? Type { get; set; }

        public string? ObligationId { get; set; }

        public string? ReferenceKind { get; set; }

        public bool ReferenceKindNull { get; set; }

        public string? ExtraProperty { get; set; }
    }

    public sealed class AssumptionOptions
    {
        public string? Id { get; set; }
    }

    public sealed class TrustOptions
    {
        public string? Consumer { get; set; }

        public string? ApprovalPr { get; set; }

        public string? ReviewAfter { get; set; }

        public bool ReviewAfterNull { get; set; }

        public IReadOnlyList<string>? AssumptionIds { get; set; }

        public IReadOnlyList<string>? BoundArtifactHashes { get; set; }
    }

    public sealed class ManifestOptions
    {
        public string? SchemaVersion { get; set; }

        public string? ExtraRootProperty { get; set; }

        public ObligationOptions? AddObligation { get; set; }

        public ObligationOptions? SubObligation { get; set; }

        public EdgeOptions? Edge { get; set; }

        public AssumptionOptions? AddAssumption { get; set; }

        public AssumptionOptions? SubAssumption { get; set; }

        public TrustOptions? AddTrust { get; set; }

        public TrustOptions? SubTrust { get; set; }
    }

    /// <summary>Builds a receipt for an obligation with default world bindings; deterministic and byte-stable.</summary>
    public static BuiltReceipt BuildReceipt(string obligationId, ReceiptOptions? options = null)
    {
        bool isAdd = string.Equals(obligationId, AddObligationId, StringComparison.Ordinal);
        string intentHash = isAdd ? AddIntentHash : SubIntentHash;
        string contractHash = isAdd ? AddContractHash : SubContractHash;
        string testHash = isAdd ? AddTestHash : SubTestHash;
        string implHash = isAdd ? AddImplHash : SubImplHash;
        string runId = isAdd ? "9001" : "9002";
        string checkRunId = isAdd ? "5001" : "5002";
        string[] contractHashes = { AddContractHash };
        string dependencyHash = isAdd ? EmptyAggregateHash : EvidenceHashing.AggregateHash(contractHashes);
        string[] assumptionIds = isAdd ? new[] { AddAssumptionId } : new[] { SubAssumptionId };
        string[] testHashes = { testHash };
        string[] implementationHashes = { implHash };
        VerificationReceipt receipt = new(
            SchemaVersion: ReceiptParser.SchemaVersion,
            ObligationId: options?.ObligationId ?? obligationId,
            Repository: Repository,
            Commit: options?.Commit ?? ManifestCommit,
            IntentSha256: options?.IntentSha256 ?? intentHash,
            ContractSha256: contractHash,
            TestsSha256: options?.TestsSha256 ?? EvidenceHashing.AggregateHash(testHashes),
            ImplementationSha256: EvidenceHashing.AggregateHash(implementationHashes),
            ConfigurationSha256: ConfigurationHash,
            DependencySha256: options?.DependencySha256 ?? dependencyHash,
            SpecTreeRootSha256: RootHash,
            BackendId: "pddkit",
            BackendVersion: options?.BackendVersion ?? "1.2.3",
            BackendImageDigest: BackendDigest,
            VerifierConfigurationSha256: VerifierConfigHash,
            CiProvider: "github",
            CiRunId: options?.RunId ?? runId,
            CiRunAttempt: "1",
            CiCheckRunId: checkRunId,
            CiRunUrl: "https://ci.example/runs/" + runId,
            Verdict: ReceiptParser.VerdictText(options?.Verdict ?? ReceiptVerdict.Proved),
            OutputDigest: OutputDigest,
            StartedAt: "2026-12-27T09:00:00Z",
            FinishedAt: "2026-12-27T09:01:00Z",
            ReceiptHash: "sha256:",
            ManifestPath: EvidenceManifestPaths.DefaultManifestPath,
            AssumptionIds: options?.AssumptionIds ?? assumptionIds,
            TrustedBoundaryVersion: "1",
            TrustedBoundarySize: "0",
            UnresolvedLimitations: NoneLimitations);
        string integrity = ReceiptParser.ComputeIntegrityHash(receipt);
        VerificationReceipt final = receipt with { ReceiptHash = options?.ReceiptHashOverride ?? "sha256:" + integrity };
        string json = ReceiptParser.SerializeReceipt(final);
        return new BuiltReceipt(json, EvidenceHashing.Sha256Hex(json));
    }

    /// <summary>Builds the full manifest JSON with the default world, applying option overrides.</summary>
    public static string ManifestJson(ManifestOptions? options = null)
    {
        List<string> properties = new()
        {
            Property("schemaVersion", options?.SchemaVersion ?? ManifestParser.SchemaVersion),
            Property("repository", Repository),
            Property("commit", ManifestCommit),
            NestedProperty("specTree", "{\n      " + Property("commit", SpecTreeCommit) + ",\n      " + Property("rootHash", RootHash) + "\n    }"),
            NestedProperty("obligations", "[\n      " + ObligationJson(AddObligationId, options?.AddObligation) + ",\n      " + ObligationJson(SubObligationId, options?.SubObligation) + "\n    ]"),
            NestedProperty("hierarchyObligations", "[\n      " + EdgeJson(options?.Edge) + "\n    ]"),
            NestedProperty("assumptions", "[\n      " + AssumptionJson(AddAssumptionId, "contracts/add.contract", AddContractHash, "Addition inputs are within the checked integer range.", options?.AddAssumption) + ",\n      " + AssumptionJson(SubAssumptionId, "contracts/sub.contract", SubContractHash, "Subtraction never underflows the checked integer range.", options?.SubAssumption) + "\n    ]"),
            NestedProperty("trustDecisions", "[\n      " + TrustJson(AddTrustId, AddAssumptionId, AddObligationId, "201", AddContractHash, options?.AddTrust) + ",\n      " + TrustJson(SubTrustId, SubAssumptionId, SubObligationId, "202", SubContractHash, options?.SubTrust) + "\n    ]"),
        };
        if (options?.ExtraRootProperty is not null)
        {
            properties.Add(options.ExtraRootProperty);
        }

        return "{\n  " + string.Join(",\n  ", properties) + "\n}";
    }

    /// <summary>Parses the fixture manifest; fails the test when the fixture drifts from the schema.</summary>
    public static EvidenceManifest Manifest(ManifestOptions? options = null)
    {
        ManifestParseResult parsed = ManifestParser.Parse(ManifestJson(options));
        if (parsed.Manifest is null)
        {
            throw new InvalidOperationException("fixture manifest failed to parse: " + string.Join("; ", parsed.Errors));
        }

        return parsed.Manifest;
    }

    /// <summary>Default artifact source with all bound artifact bodies and receipts; optional mutation.</summary>
    public static InMemoryArtifactSource Artifacts(Action<Dictionary<string, string>>? mutate = null)
    {
        Dictionary<string, string> artifacts = new(StringComparer.Ordinal)
        {
            ["intent/add.ai"] = "intent-add-body",
            ["intent/sub.ai"] = "intent-sub-body",
            ["contracts/add.contract"] = "contract-add-body",
            ["contracts/sub.contract"] = "contract-sub-body",
            ["tests/add.test"] = "test-add-body",
            ["tests/sub.test"] = "test-sub-body",
            ["src/Add.cs"] = "impl-add-body",
            ["src/Sub.cs"] = "impl-sub-body",
            ["receipts/add-receipt.json"] = BuildReceipt(AddObligationId).Json,
            ["receipts/sub-receipt.json"] = BuildReceipt(SubObligationId).Json,
        };
        mutate?.Invoke(artifacts);
        return new InMemoryArtifactSource(artifacts);
    }

    /// <summary>Default approval authority with merged Intent Seat and trust PRs; optional mutation.</summary>
    public static StaticApprovalAuthority Approvals(Action<Dictionary<string, ApprovalDecision>>? mutate = null)
    {
        Dictionary<string, ApprovalDecision> decisions = new(StringComparer.Ordinal)
        {
            ["101"] = new ApprovalDecision(true, true, IntentSeatApprovers, BoundAddIntentHashes),
            ["102"] = new ApprovalDecision(true, true, IntentSeatApprovers, BoundAddContractHashes),
            ["103"] = new ApprovalDecision(true, true, IntentSeatApprovers, BoundSubIntentHashes),
            ["104"] = new ApprovalDecision(true, true, IntentSeatApprovers, BoundSubContractHashes),
            ["201"] = new ApprovalDecision(true, true, LarsbuchApprovers, BoundAddContractHashes),
            ["202"] = new ApprovalDecision(true, true, LarsbuchApprovers, BoundSubContractHashes),
        };
        mutate?.Invoke(decisions);
        return new StaticApprovalAuthority(decisions);
    }

    /// <summary>Default CI run authority with the two bound runs; optional mutation.</summary>
    public static StaticCiRunAuthority CiRuns(Action<Dictionary<string, CiRunDecision>>? mutate = null)
    {
        Dictionary<string, CiRunDecision> decisions = new(StringComparer.Ordinal)
        {
            ["github:9001"] = new CiRunDecision(true, true, "1", ManifestCommit),
            ["github:9002"] = new CiRunDecision(true, true, "1", ManifestCommit),
        };
        mutate?.Invoke(decisions);
        return new StaticCiRunAuthority(decisions);
    }

    /// <summary>Default evaluation options: manifest commit, pilot consumer, evaluation date 2027-01-15.</summary>
    public static EvidenceValidatorOptions Options(Action<EvidenceValidatorOptions>? configure = null)
    {
        EvidenceValidatorOptions options = new()
        {
            Approvals = Approvals(),
            CiRuns = CiRuns(),
            Artifacts = Artifacts(),
            RequestedCommit = ManifestCommit,
            Consumer = PilotConsumer,
            EvaluationDate = new DateOnly(2027, 1, 15),
        };
        configure?.Invoke(options);
        return options;
    }

    /// <summary>Evaluates a manifest (default world when null) with default authorities plus configuration.</summary>
    public static EvidenceEvaluationResult Evaluate(ManifestOptions? manifestOptions = null, Action<EvidenceValidatorOptions>? configureOptions = null)
    {
        ManifestParseResult parsed = ManifestParser.Parse(ManifestJson(manifestOptions));
        if (parsed.Manifest is null)
        {
            throw new InvalidOperationException("fixture manifest failed to parse: " + string.Join("; ", parsed.Errors));
        }

        return EvidenceValidator.Evaluate(parsed.Manifest, Options(configureOptions));
    }

    /// <summary>Evaluates and returns the projection for a single obligation.</summary>
    public static EvidenceProjection EvaluateSingle(string obligationId, ManifestOptions? manifestOptions = null, Action<EvidenceValidatorOptions>? configureOptions = null)
    {
        return Evaluate(manifestOptions, configureOptions).Projections.Single(projection => projection.ObligationId == obligationId);
    }

    private static string Property(string name, string value)
    {
        return "\"" + name + "\": \"" + value + "\"";
    }

    private static string NestedProperty(string name, string value)
    {
        return "\"" + name + "\": " + value;
    }

    private static string StringArray(IReadOnlyList<string> values)
    {
        List<string> quoted = new();
        foreach (string value in values)
        {
            quoted.Add("\"" + value + "\"");
        }

        return "[" + string.Join(", ", quoted) + "]";
    }

    private static string ObligationJson(string obligationId, ObligationOptions? options)
    {
        bool isAdd = string.Equals(obligationId, AddObligationId, StringComparison.Ordinal);
        string nodeId = isAdd ? "N-CALC" : "N-CALC-SUB";
        string intentPath = isAdd ? "intent/add.ai" : "intent/sub.ai";
        string contractPath = isAdd ? "contracts/add.contract" : "contracts/sub.contract";
        string testPath = isAdd ? "tests/add.test" : "tests/sub.test";
        string implPath = isAdd ? "src/Add.cs" : "src/Sub.cs";
        string intentHash = isAdd ? AddIntentHash : SubIntentHash;
        string contractHash = isAdd ? AddContractHash : SubContractHash;
        string testHash = isAdd ? AddTestHash : SubTestHash;
        string implHash = isAdd ? AddImplHash : SubImplHash;
        string approvalPr = isAdd ? "101" : "103";
        string contractApprovalPr = isAdd ? "102" : "104";
        string receiptPath = isAdd ? "receipts/add-receipt.json" : "receipts/sub-receipt.json";
        string assumptionId = isAdd ? AddAssumptionId : SubAssumptionId;
        string[] dependsOn = isAdd ? Array.Empty<string>() : new[] { AddObligationId };
        BuiltReceipt receipt = BuildReceipt(obligationId, options?.Receipt);
        List<string> properties = new()
        {
            Property("id", options?.Id ?? obligationId),
            Property("nodeId", nodeId),
            NestedProperty("intent", BindingJson(intentPath, options?.IntentSha256 ?? intentHash, options?.ApprovalPr ?? approvalPr, options?.ApprovalActor ?? "intent-seat")),
            NestedProperty("contract", BindingJson(contractPath, contractHash, contractApprovalPr, "intent-seat")),
            NestedProperty("tests", "[\n        " + TestJson(testPath, testHash) + "\n      ]"),
            NestedProperty("implementation", "[\n        " + ImplementationJson(implPath, options?.ImplCommit ?? ManifestCommit, implHash) + "\n      ]"),
            NestedProperty("backend", "{\n        " + Property("id", "pddkit") + ",\n        " + Property("version", "1.2.3") + ",\n        " + Property("imageDigest", BackendDigest) + "\n      }"),
            NestedProperty("ci", "{\n        " + Property("provider", "github") + ",\n        " + Property("runId", isAdd ? "9001" : "9002") + ",\n        " + Property("runAttempt", "1") + ",\n        " + Property("checkRunId", isAdd ? "5001" : "5002") + "\n      }"),
        };
        if (options?.ReceiptNone == true)
        {
            properties.Add(NestedProperty("receipt", "null"));
        }
        else
        {
            properties.Add(NestedProperty("receipt", "{\n        " + Property("path", receiptPath) + ",\n        " + Property("sha256", options?.ReceiptSha256 ?? "sha256:" + receipt.Sha256) + "\n      }"));
        }

        string[] defaultAssumptionIds = { assumptionId };
        properties.Add(NestedProperty("assumptionIds", StringArray(options?.AssumptionIds ?? defaultAssumptionIds)));
        properties.Add(NestedProperty("dependsOnObligationIds", StringArray(options?.DependsOn ?? dependsOn)));
        if (options?.ExtraProperty is not null)
        {
            properties.Add(options.ExtraProperty);
        }

        if (options?.DropProperty is null)
        {
            return "{\n      " + string.Join(",\n      ", properties) + "\n    }";
        }

        List<string> kept = new();
        foreach (string property in properties)
        {
            if (!property.Contains("\"" + options.DropProperty + "\":", StringComparison.Ordinal))
            {
                kept.Add(property);
            }
        }

        return "{\n      " + string.Join(",\n      ", kept) + "\n    }";
    }

    private static string BindingJson(string path, string sha256, string approvalPr, string actor)
    {
        return "{\n        " + Property("path", path) + ",\n        " + Property("sha256", sha256)
            + ",\n        " + NestedProperty("approval", "{\n          " + Property("pr", approvalPr) + ",\n          " + Property("actor", actor) + "\n        }") + "\n      }";
    }

    private static string TestJson(string path, string sha256)
    {
        string[] covers = { "CL-ADD" };
        return "{\n          " + Property("path", path) + ",\n          " + Property("sha256", sha256)
            + ",\n          " + NestedProperty("covers", StringArray(covers)) + "\n        }";
    }

    private static string ImplementationJson(string path, string commit, string sha256)
    {
        return "{\n          " + Property("path", path) + ",\n          " + Property("commit", commit) + ",\n          " + Property("sha256", sha256) + "\n        }";
    }

    private static string EdgeJson(EdgeOptions? options)
    {
        string[] requiredIds = { AddObligationId };
        List<string> properties = new()
        {
            Property("id", options?.Id ?? EdgeId),
            Property("type", options?.Type ?? "references"),
            Property("sourceNodeId", "N-CALC-SUB"),
            Property("targetNodeId", "N-CALC"),
            Property("obligationId", options?.ObligationId ?? SubObligationId),
            NestedProperty("requiredObligationIds", StringArray(requiredIds)),
            NestedProperty("interactionObligationIds", StringArray(Array.Empty<string>())),
        };
        if (options?.ReferenceKindNull == true)
        {
            properties.Add(NestedProperty("referenceKind", "null"));
        }
        else
        {
            properties.Add(Property("referenceKind", options?.ReferenceKind ?? "dependency"));
        }

        if (options?.ExtraProperty is not null)
        {
            properties.Add(options.ExtraProperty);
        }

        return "{\n      " + string.Join(",\n      ", properties) + "\n    }";
    }

    private static string AssumptionJson(string id, string artifactPath, string artifactHash, string statement, AssumptionOptions? options)
    {
        List<string> properties = new()
        {
            Property("id", options?.Id ?? id),
            Property("statement", statement),
            NestedProperty("source", "{\n        " + Property("artifactPath", artifactPath) + ",\n        " + Property("sha256", artifactHash) + "\n      }"),
        };
        return "{\n      " + string.Join(",\n      ", properties) + "\n    }";
    }

    private static string TrustJson(string id, string assumptionId, string obligationId, string approvalPr, string boundHash, TrustOptions? options)
    {
        string[] defaultAssumptionIds = { assumptionId };
        string[] obligationIds = { obligationId };
        string[] defaultBoundHashes = { "sha256:" + boundHash };
        List<string> properties = new()
        {
            Property("id", id),
            NestedProperty("assumptionIds", StringArray(options?.AssumptionIds ?? defaultAssumptionIds)),
            Property("consumer", options?.Consumer ?? PilotConsumer),
            NestedProperty("obligationIds", StringArray(obligationIds)),
            Property("approvedBy", "larsbuch"),
            Property("approvalPr", options?.ApprovalPr ?? approvalPr),
            NestedProperty("boundArtifactHashes", StringArray(options?.BoundArtifactHashes ?? defaultBoundHashes)),
        };
        if (options?.ReviewAfterNull == true)
        {
            properties.Add(NestedProperty("reviewAfter", "null"));
        }
        else
        {
            properties.Add(Property("reviewAfter", options?.ReviewAfter ?? "2027-06-01"));
        }

        return "{\n      " + string.Join(",\n      ", properties) + "\n    }";
    }
}