using System.Globalization;
using System.Text.Json;

namespace SpecTreeGenerator.Evidence;

/// <summary>Strict fail-closed parser for h6pe/v1 evidence manifests (TDS-0002 section 7.2).</summary>
public static class ManifestParser
{
    /// <summary>The only supported manifest schema version.</summary>
    public const string SchemaVersion = "h6pe/v1";

    internal static readonly string[] SelfAssertedFacets =
    {
        "semanticState", "validated", "validation", "verified", "verification",
        "proved", "refuted", "inconclusive", "error", "notRun", "freshness",
        "current", "currentProofClaim", "trust", "trusted", "untrusted",
    };

    private static readonly string[] RootProperties =
    {
        "schemaVersion", "repository", "commit", "specTree", "obligations",
        "hierarchyObligations", "assumptions", "trustDecisions",
    };

    private static readonly string[] SpecTreeProperties = { "commit", "rootHash" };
    private static readonly string[] ApprovalProperties = { "pr", "actor" };
    private static readonly string[] IntentProperties = { "path", "sha256", "approval" };
    private static readonly string[] TestProperties = { "path", "sha256", "covers" };
    private static readonly string[] ImplementationProperties = { "path", "commit", "sha256" };
    private static readonly string[] BackendProperties = { "id", "version", "imageDigest" };
    private static readonly string[] CiProperties = { "provider", "runId", "runAttempt", "checkRunId" };
    private static readonly string[] ReceiptProperties = { "path", "sha256" };

    private static readonly string[] ObligationProperties =
    {
        "id", "nodeId", "intent", "contract", "tests", "implementation",
        "backend", "ci", "receipt", "assumptionIds", "dependsOnObligationIds",
    };

    private static readonly string[] EdgeProperties =
    {
        "id", "type", "sourceNodeId", "targetNodeId", "obligationId",
        "requiredObligationIds", "interactionObligationIds", "referenceKind",
    };

    private static readonly string[] AssumptionSourceProperties = { "artifactPath", "sha256" };
    private static readonly string[] AssumptionProperties = { "id", "statement", "source" };

    private static readonly string[] TrustProperties =
    {
        "id", "assumptionIds", "consumer", "obligationIds", "approvedBy",
        "approvalPr", "boundArtifactHashes", "reviewAfter",
    };

    /// <summary>Parses a manifest; missing, malformed or self-asserted evidence fails closed.</summary>
    public static ManifestParseResult Parse(string json)
    {
        List<string> errors = new();
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            EvidenceManifest? manifest = ParseManifest(document.RootElement, errors);
            if (manifest is null)
            {
                return new ManifestParseResult(null, errors);
            }

            return new ManifestParseResult(manifest, errors);
        }
        catch (JsonException exception)
        {
            errors.Add($"manifest is not valid JSON: {exception.Message}");
            return new ManifestParseResult(null, errors);
        }
    }

    private static EvidenceManifest? ParseManifest(JsonElement element, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, "manifest", errors)
            || !JsonParsing.RejectUnknown(element, RootProperties, "manifest", errors)
            || !JsonParsing.RequireAll(element, RootProperties, "manifest", errors))
        {
            return null;
        }

        string? schemaVersion = JsonParsing.ReadString(element, "schemaVersion", "manifest.schemaVersion", errors);
        if (schemaVersion is null || !string.Equals(schemaVersion, SchemaVersion, StringComparison.Ordinal))
        {
            errors.Add($"manifest.schemaVersion must be '{SchemaVersion}' but was '{schemaVersion ?? "<missing>"}'.");
            return null;
        }

        string? repository = JsonParsing.ReadString(element, "repository", "manifest.repository", errors);
        string? commit = JsonParsing.ReadString(element, "commit", "manifest.commit", errors);
        SpecTreeBinding? specTree = ParseSpecTree(element.GetProperty("specTree"), errors);
        IReadOnlyList<Obligation>? obligations = ParseObligations(element.GetProperty("obligations"), errors);
        IReadOnlyList<HierarchyEdge>? edges = ParseEdges(element.GetProperty("hierarchyObligations"), errors);
        IReadOnlyList<AssumptionRecord>? assumptions = ParseAssumptions(element.GetProperty("assumptions"), errors);
        IReadOnlyList<TrustDecision>? trustDecisions = ParseTrustDecisions(element.GetProperty("trustDecisions"), errors);
        if (repository is null || commit is null || specTree is null || obligations is null
            || edges is null || assumptions is null || trustDecisions is null)
        {
            return null;
        }

        return new EvidenceManifest(schemaVersion, repository, commit, specTree, obligations, edges, assumptions, trustDecisions);
    }

    private static SpecTreeBinding? ParseSpecTree(JsonElement element, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, "manifest.specTree", errors)
            || !JsonParsing.RejectUnknown(element, SpecTreeProperties, "manifest.specTree", errors)
            || !JsonParsing.RequireAll(element, SpecTreeProperties, "manifest.specTree", errors))
        {
            return null;
        }

        string? commit = JsonParsing.ReadString(element, "commit", "manifest.specTree.commit", errors);
        string? rootHash = JsonParsing.ReadString(element, "rootHash", "manifest.specTree.rootHash", errors);
        if (commit is null || rootHash is null)
        {
            return null;
        }

        return new SpecTreeBinding(commit, rootHash);
    }

    private static IReadOnlyList<Obligation>? ParseObligations(JsonElement element, List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add("manifest.obligations must be an array.");
            return null;
        }

        List<Obligation> obligations = new();
        int index = 0;
        foreach (JsonElement item in element.EnumerateArray())
        {
            Obligation? obligation = ParseObligation(item, $"manifest.obligations[{index}]", errors);
            if (obligation is null)
            {
                return null;
            }

            obligations.Add(obligation);
            index++;
        }

        return obligations;
    }

    private static Obligation? ParseObligation(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, ObligationProperties, path, errors)
            || !JsonParsing.RequireAll(element, ObligationProperties, path, errors))
        {
            return null;
        }

        string? id = JsonParsing.ReadString(element, "id", path + ".id", errors);
        string? nodeId = JsonParsing.ReadString(element, "nodeId", path + ".nodeId", errors);
        IntentBinding? intent = ParseIntent(element.GetProperty("intent"), path + ".intent", errors);
        ContractBinding? contract = ParseContract(element.GetProperty("contract"), path + ".contract", errors);
        IReadOnlyList<TestBinding>? tests = ParseTests(element.GetProperty("tests"), path + ".tests", errors);
        IReadOnlyList<ImplementationBinding>? implementation = ParseImplementations(element.GetProperty("implementation"), path + ".implementation", errors);
        BackendInfo? backend = ParseBackend(element.GetProperty("backend"), path + ".backend", errors);
        CiReference? ci = ParseCi(element.GetProperty("ci"), path + ".ci", errors);
        ReceiptReference? receipt = ParseOptionalReceipt(element, path, errors);
        IReadOnlyList<string>? assumptionIds = JsonParsing.ReadStringArray(element, "assumptionIds", path + ".assumptionIds", errors);
        IReadOnlyList<string>? dependsOnObligationIds = JsonParsing.ReadStringArray(element, "dependsOnObligationIds", path + ".dependsOnObligationIds", errors);
        if (id is null || nodeId is null || intent is null || contract is null || tests is null
            || implementation is null || backend is null || ci is null || assumptionIds is null
            || dependsOnObligationIds is null)
        {
            return null;
        }

        return new Obligation(id, nodeId, intent, contract, tests, implementation, backend, ci, receipt, assumptionIds, dependsOnObligationIds);
    }

    private static IntentBinding? ParseIntent(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, IntentProperties, path, errors)
            || !JsonParsing.RequireAll(element, IntentProperties, path, errors))
        {
            return null;
        }

        string? artifactPath = JsonParsing.ReadString(element, "path", path + ".path", errors);
        string? sha256 = JsonParsing.ReadString(element, "sha256", path + ".sha256", errors);
        ApprovalReference? approval = ParseApproval(element.GetProperty("approval"), path + ".approval", errors);
        if (artifactPath is null || sha256 is null || approval is null)
        {
            return null;
        }

        return new IntentBinding(artifactPath, sha256, approval);
    }

    private static ContractBinding? ParseContract(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, IntentProperties, path, errors)
            || !JsonParsing.RequireAll(element, IntentProperties, path, errors))
        {
            return null;
        }

        string? artifactPath = JsonParsing.ReadString(element, "path", path + ".path", errors);
        string? sha256 = JsonParsing.ReadString(element, "sha256", path + ".sha256", errors);
        ApprovalReference? approval = ParseApproval(element.GetProperty("approval"), path + ".approval", errors);
        if (artifactPath is null || sha256 is null || approval is null)
        {
            return null;
        }

        return new ContractBinding(artifactPath, sha256, approval);
    }

    private static ApprovalReference? ParseApproval(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, ApprovalProperties, path, errors)
            || !JsonParsing.RequireAll(element, ApprovalProperties, path, errors))
        {
            return null;
        }

        string? pr = JsonParsing.ReadStringOrNumber(element, "pr", path + ".pr", errors);
        string? actor = JsonParsing.ReadString(element, "actor", path + ".actor", errors);
        if (pr is null || actor is null)
        {
            return null;
        }

        return new ApprovalReference(pr, actor);
    }

    private static IReadOnlyList<TestBinding>? ParseTests(JsonElement element, string path, List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add(path + " must be an array.");
            return null;
        }

        List<TestBinding> tests = new();
        int index = 0;
        foreach (JsonElement item in element.EnumerateArray())
        {
            string itemPath = path + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
            if (!JsonParsing.IsObject(item, itemPath, errors)
                || !JsonParsing.RejectUnknown(item, TestProperties, itemPath, errors)
                || !JsonParsing.RequireAll(item, TestProperties, itemPath, errors))
            {
                return null;
            }

            string? artifactPath = JsonParsing.ReadString(item, "path", itemPath + ".path", errors);
            string? sha256 = JsonParsing.ReadString(item, "sha256", itemPath + ".sha256", errors);
            IReadOnlyList<string>? covers = JsonParsing.ReadStringArray(item, "covers", itemPath + ".covers", errors);
            if (artifactPath is null || sha256 is null || covers is null)
            {
                return null;
            }

            tests.Add(new TestBinding(artifactPath, sha256, covers));
            index++;
        }

        return tests;
    }

    private static IReadOnlyList<ImplementationBinding>? ParseImplementations(JsonElement element, string path, List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add(path + " must be an array.");
            return null;
        }

        List<ImplementationBinding> implementations = new();
        int index = 0;
        foreach (JsonElement item in element.EnumerateArray())
        {
            string itemPath = path + "[" + index.ToString(CultureInfo.InvariantCulture) + "]";
            if (!JsonParsing.IsObject(item, itemPath, errors)
                || !JsonParsing.RejectUnknown(item, ImplementationProperties, itemPath, errors)
                || !JsonParsing.RequireAll(item, ImplementationProperties, itemPath, errors))
            {
                return null;
            }

            string? artifactPath = JsonParsing.ReadString(item, "path", itemPath + ".path", errors);
            string? commit = JsonParsing.ReadString(item, "commit", itemPath + ".commit", errors);
            string? sha256 = JsonParsing.ReadString(item, "sha256", itemPath + ".sha256", errors);
            if (artifactPath is null || commit is null || sha256 is null)
            {
                return null;
            }

            implementations.Add(new ImplementationBinding(artifactPath, commit, sha256));
            index++;
        }

        return implementations;
    }

    private static BackendInfo? ParseBackend(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, BackendProperties, path, errors)
            || !JsonParsing.RequireAll(element, BackendProperties, path, errors))
        {
            return null;
        }

        string? id = JsonParsing.ReadString(element, "id", path + ".id", errors);
        string? version = JsonParsing.ReadString(element, "version", path + ".version", errors);
        string? imageDigest = JsonParsing.ReadString(element, "imageDigest", path + ".imageDigest", errors);
        if (id is null || version is null || imageDigest is null)
        {
            return null;
        }

        return new BackendInfo(id, version, imageDigest);
    }

    private static CiReference? ParseCi(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, CiProperties, path, errors)
            || !JsonParsing.RequireAll(element, CiProperties, path, errors))
        {
            return null;
        }

        string? provider = JsonParsing.ReadString(element, "provider", path + ".provider", errors);
        string? runId = JsonParsing.ReadString(element, "runId", path + ".runId", errors);
        string? runAttempt = JsonParsing.ReadString(element, "runAttempt", path + ".runAttempt", errors);
        string? checkRunId = JsonParsing.ReadString(element, "checkRunId", path + ".checkRunId", errors);
        if (provider is null || runId is null || runAttempt is null || checkRunId is null)
        {
            return null;
        }

        return new CiReference(provider, runId, runAttempt, checkRunId);
    }

    private static ReceiptReference? ParseOptionalReceipt(JsonElement parent, string path, List<string> errors)
    {
        if (!parent.TryGetProperty("receipt", out JsonElement element) || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(path + ".receipt must be an object or null.");
            return null;
        }

        if (!JsonParsing.RejectUnknown(element, ReceiptProperties, path + ".receipt", errors)
            || !JsonParsing.RequireAll(element, ReceiptProperties, path + ".receipt", errors))
        {
            return null;
        }

        string? artifactPath = JsonParsing.ReadString(element, "path", path + ".receipt.path", errors);
        string? sha256 = JsonParsing.ReadString(element, "sha256", path + ".receipt.sha256", errors);
        if (artifactPath is null || sha256 is null)
        {
            return null;
        }

        return new ReceiptReference(artifactPath, sha256);
    }

    private static IReadOnlyList<HierarchyEdge>? ParseEdges(JsonElement element, List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add("manifest.hierarchyObligations must be an array.");
            return null;
        }

        List<HierarchyEdge> edges = new();
        int index = 0;
        foreach (JsonElement item in element.EnumerateArray())
        {
            HierarchyEdge? edge = ParseEdge(item, $"manifest.hierarchyObligations[{index}]", errors);
            if (edge is null)
            {
                return null;
            }

            edges.Add(edge);
            index++;
        }

        return edges;
    }

    private static HierarchyEdge? ParseEdge(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, EdgeProperties, path, errors)
            || !JsonParsing.RequireAll(element, EdgeProperties, path, errors))
        {
            return null;
        }

        string? id = JsonParsing.ReadString(element, "id", path + ".id", errors);
        string? typeText = JsonParsing.ReadString(element, "type", path + ".type", errors);
        string? sourceNodeId = JsonParsing.ReadString(element, "sourceNodeId", path + ".sourceNodeId", errors);
        string? targetNodeId = JsonParsing.ReadString(element, "targetNodeId", path + ".targetNodeId", errors);
        string? obligationId = JsonParsing.ReadString(element, "obligationId", path + ".obligationId", errors);
        IReadOnlyList<string>? requiredObligationIds = JsonParsing.ReadStringArray(element, "requiredObligationIds", path + ".requiredObligationIds", errors);
        IReadOnlyList<string>? interactionObligationIds = JsonParsing.ReadStringArray(element, "interactionObligationIds", path + ".interactionObligationIds", errors);
        ReferenceKind? referenceKind = ReadReferenceKind(element, path + ".referenceKind", errors);
        EdgeType? type = ReadEdgeType(typeText, path + ".type", errors);
        if (id is null || sourceNodeId is null || targetNodeId is null || obligationId is null
            || requiredObligationIds is null || interactionObligationIds is null || type is null)
        {
            return null;
        }

        return new HierarchyEdge(id, type.Value, sourceNodeId, targetNodeId, obligationId, requiredObligationIds, interactionObligationIds, referenceKind);
    }

    private static EdgeType? ReadEdgeType(string? text, string path, List<string> errors)
    {
        if (string.Equals(text, "inherits", StringComparison.Ordinal))
        {
            return EdgeType.Inherits;
        }

        if (string.Equals(text, "composes", StringComparison.Ordinal))
        {
            return EdgeType.Composes;
        }

        if (string.Equals(text, "references", StringComparison.Ordinal))
        {
            return EdgeType.References;
        }

        errors.Add(path + " must be 'inherits', 'composes' or 'references'.");
        return null;
    }

    private static ReferenceKind? ReadReferenceKind(JsonElement parent, string path, List<string> errors)
    {
        if (!parent.TryGetProperty("referenceKind", out JsonElement element) || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            errors.Add(path + " must be a string or null.");
            return null;
        }

        string? text = element.GetString();
        if (string.Equals(text, "informational", StringComparison.Ordinal))
        {
            return ReferenceKind.Informational;
        }

        if (string.Equals(text, "dependency", StringComparison.Ordinal))
        {
            return ReferenceKind.Dependency;
        }

        if (string.Equals(text, "trusted-input", StringComparison.Ordinal))
        {
            return ReferenceKind.TrustedInput;
        }

        errors.Add(path + " must be 'informational', 'dependency' or 'trusted-input'.");
        return null;
    }

    private static IReadOnlyList<AssumptionRecord>? ParseAssumptions(JsonElement element, List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add("manifest.assumptions must be an array.");
            return null;
        }

        List<AssumptionRecord> assumptions = new();
        int index = 0;
        foreach (JsonElement item in element.EnumerateArray())
        {
            AssumptionRecord? assumption = ParseAssumption(item, $"manifest.assumptions[{index}]", errors);
            if (assumption is null)
            {
                return null;
            }

            assumptions.Add(assumption);
            index++;
        }

        return assumptions;
    }

    private static AssumptionRecord? ParseAssumption(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, AssumptionProperties, path, errors)
            || !JsonParsing.RequireAll(element, AssumptionProperties, path, errors))
        {
            return null;
        }

        string? id = JsonParsing.ReadString(element, "id", path + ".id", errors);
        string? statement = JsonParsing.ReadString(element, "statement", path + ".statement", errors);
        AssumptionSource? source = ParseAssumptionSource(element.GetProperty("source"), path + ".source", errors);
        if (id is null || statement is null || source is null)
        {
            return null;
        }

        return new AssumptionRecord(id, statement, source);
    }

    private static AssumptionSource? ParseAssumptionSource(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, AssumptionSourceProperties, path, errors)
            || !JsonParsing.RequireAll(element, AssumptionSourceProperties, path, errors))
        {
            return null;
        }

        string? artifactPath = JsonParsing.ReadString(element, "artifactPath", path + ".artifactPath", errors);
        string? sha256 = JsonParsing.ReadString(element, "sha256", path + ".sha256", errors);
        if (artifactPath is null || sha256 is null)
        {
            return null;
        }

        return new AssumptionSource(artifactPath, sha256);
    }

    private static IReadOnlyList<TrustDecision>? ParseTrustDecisions(JsonElement element, List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add("manifest.trustDecisions must be an array.");
            return null;
        }

        List<TrustDecision> decisions = new();
        int index = 0;
        foreach (JsonElement item in element.EnumerateArray())
        {
            TrustDecision? decision = ParseTrustDecision(item, $"manifest.trustDecisions[{index}]", errors);
            if (decision is null)
            {
                return null;
            }

            decisions.Add(decision);
            index++;
        }

        return decisions;
    }

    private static TrustDecision? ParseTrustDecision(JsonElement element, string path, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, path, errors)
            || !JsonParsing.RejectUnknown(element, TrustProperties, path, errors)
            || !JsonParsing.RequireAll(element, TrustProperties, path, errors))
        {
            return null;
        }

        string? id = JsonParsing.ReadString(element, "id", path + ".id", errors);
        IReadOnlyList<string>? assumptionIds = JsonParsing.ReadStringArray(element, "assumptionIds", path + ".assumptionIds", errors);
        string? consumer = JsonParsing.ReadString(element, "consumer", path + ".consumer", errors);
        IReadOnlyList<string>? obligationIds = JsonParsing.ReadStringArray(element, "obligationIds", path + ".obligationIds", errors);
        string? approvedBy = JsonParsing.ReadString(element, "approvedBy", path + ".approvedBy", errors);
        string? approvalPr = JsonParsing.ReadStringOrNumber(element, "approvalPr", path + ".approvalPr", errors);
        IReadOnlyList<string>? boundArtifactHashes = JsonParsing.ReadStringArray(element, "boundArtifactHashes", path + ".boundArtifactHashes", errors);
        DateOnly? reviewAfter = ReadOptionalDate(element, "reviewAfter", path + ".reviewAfter", errors);
        if (id is null || assumptionIds is null || consumer is null || obligationIds is null
            || approvedBy is null || approvalPr is null || boundArtifactHashes is null)
        {
            return null;
        }

        return new TrustDecision(id, assumptionIds, consumer, obligationIds, approvedBy, approvalPr, boundArtifactHashes, reviewAfter);
    }

    private static DateOnly? ReadOptionalDate(JsonElement parent, string name, string path, List<string> errors)
    {
        if (!parent.TryGetProperty(name, out JsonElement element) || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            errors.Add(path + " must be a string or null.");
            return null;
        }

        string text = element.GetString() ?? string.Empty;
        if (DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed))
        {
            return parsed;
        }

        errors.Add(path + " must be an ISO-8601 date (yyyy-MM-dd).");
        return null;
    }
}

/// <summary>Shared strict JSON helpers for evidence parsers.</summary>
internal static class JsonParsing
{
    internal static bool IsObject(JsonElement element, string path, List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add(path + " must be a JSON object.");
            return false;
        }

        return true;
    }

    internal static bool RejectUnknown(JsonElement element, IReadOnlyList<string> allowed, string path, List<string> errors)
    {
        bool ok = true;
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (Contains(allowed, property.Name))
            {
                continue;
            }

            ok = false;
            if (Contains(ManifestParser.SelfAssertedFacets, property.Name))
            {
                errors.Add($"self-asserted evidence facet rejected: '{property.Name}'");
            }
            else
            {
                errors.Add($"unknown property '{property.Name}' in {path}");
            }
        }

        return ok;
    }

    internal static bool RequireAll(JsonElement element, IReadOnlyList<string> properties, string path, List<string> errors)
    {
        bool ok = true;
        foreach (string property in properties)
        {
            if (!element.TryGetProperty(property, out _))
            {
                errors.Add($"{path}.{property} is required.");
                ok = false;
            }
        }

        return ok;
    }

    internal static string? ReadString(JsonElement parent, string name, string path, List<string> errors)
    {
        if (!parent.TryGetProperty(name, out JsonElement element))
        {
            errors.Add($"{path} is required.");
            return null;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            errors.Add($"{path} must be a string.");
            return null;
        }

        string text = element.GetString() ?? string.Empty;
        if (text.Length == 0)
        {
            errors.Add($"{path} must not be empty.");
            return null;
        }

        return text;
    }

    internal static string? ReadStringOrNumber(JsonElement parent, string name, string path, List<string> errors)
    {
        if (!parent.TryGetProperty(name, out JsonElement element))
        {
            errors.Add($"{path} is required.");
            return null;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out long value))
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        return ReadString(parent, name, path, errors);
    }

    internal static IReadOnlyList<string>? ReadStringArray(JsonElement parent, string name, string path, List<string> errors)
    {
        if (!parent.TryGetProperty(name, out JsonElement element))
        {
            errors.Add($"{path} is required.");
            return null;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            errors.Add($"{path} must be an array.");
            return null;
        }

        List<string> items = new();
        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                errors.Add($"{path} must contain only strings.");
                return null;
            }

            string text = item.GetString() ?? string.Empty;
            if (text.Length == 0)
            {
                errors.Add($"{path} must not contain empty entries.");
                return null;
            }

            items.Add(text);
        }

        return items;
    }

    private static bool Contains(IReadOnlyList<string> values, string value)
    {
        foreach (string candidate in values)
        {
            if (string.Equals(candidate, value, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}