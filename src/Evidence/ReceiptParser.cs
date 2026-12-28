using System.Text;
using System.Text.Json;

namespace SpecTreeGenerator.Evidence;

/// <summary>Verification receipt per TDS-0002 section 9.2, ordered by field group.</summary>
public sealed record VerificationReceipt(
    string SchemaVersion,
    string ObligationId,
    string Repository,
    string Commit,
    string IntentSha256,
    string ContractSha256,
    string TestsSha256,
    string ImplementationSha256,
    string ConfigurationSha256,
    string DependencySha256,
    string SpecTreeRootSha256,
    string BackendId,
    string BackendVersion,
    string BackendImageDigest,
    string VerifierConfigurationSha256,
    string CiProvider,
    string CiRunId,
    string CiRunAttempt,
    string CiCheckRunId,
    string CiRunUrl,
    string Verdict,
    string OutputDigest,
    string StartedAt,
    string FinishedAt,
    string ReceiptHash,
    string ManifestPath,
    IReadOnlyList<string> AssumptionIds,
    string TrustedBoundaryVersion,
    string TrustedBoundarySize,
    IReadOnlyList<string> UnresolvedLimitations);

/// <summary>Strict fail-closed parser for h6pe-receipt/v1 verification receipts (TDS-0002 section 9.2).</summary>
public static class ReceiptParser
{
    /// <summary>The only supported receipt schema version.</summary>
    public const string SchemaVersion = "h6pe-receipt/v1";

    private static readonly string[] ReceiptProperties =
    {
        "schemaVersion", "obligationId", "repository", "commit", "intentSha256",
        "contractSha256", "testsSha256", "implementationSha256", "configurationSha256",
        "dependencySha256", "specTreeRootSha256", "backendId", "backendVersion",
        "backendImageDigest", "verifierConfigurationSha256", "ciProvider", "ciRunId",
        "ciRunAttempt", "ciCheckRunId", "ciRunUrl", "verdict", "outputDigest",
        "startedAt", "finishedAt", "receiptHash", "manifestPath", "assumptionIds",
        "trustedBoundaryVersion", "trustedBoundarySize", "unresolvedLimitations",
    };

    /// <summary>Parses a receipt; missing or malformed fields fail closed.</summary>
    public static ReceiptParseResult Parse(string json)
    {
        List<string> errors = new();
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            VerificationReceipt? receipt = ParseReceipt(document.RootElement, errors);
            if (receipt is null)
            {
                return new ReceiptParseResult(null, errors);
            }

            return new ReceiptParseResult(receipt, errors);
        }
        catch (JsonException exception)
        {
            errors.Add($"receipt is not valid JSON: {exception.Message}");
            return new ReceiptParseResult(null, errors);
        }
    }

    /// <summary>Canonical verdict text for a receipt verdict.</summary>
    public static string VerdictText(ReceiptVerdict verdict)
    {
        if (verdict == ReceiptVerdict.Proved)
        {
            return "proved";
        }

        if (verdict == ReceiptVerdict.Refuted)
        {
            return "refuted";
        }

        if (verdict == ReceiptVerdict.Inconclusive)
        {
            return "inconclusive";
        }

        return "error";
    }

    /// <summary>Maps verdict text to a verdict; unknown text yields null.</summary>
    public static ReceiptVerdict? TryGetVerdict(string? text)
    {
        if (string.Equals(text, "proved", StringComparison.Ordinal))
        {
            return ReceiptVerdict.Proved;
        }

        if (string.Equals(text, "refuted", StringComparison.Ordinal))
        {
            return ReceiptVerdict.Refuted;
        }

        if (string.Equals(text, "inconclusive", StringComparison.Ordinal))
        {
            return ReceiptVerdict.Inconclusive;
        }

        if (string.Equals(text, "error", StringComparison.Ordinal))
        {
            return ReceiptVerdict.Error;
        }

        return null;
    }

    /// <summary>Integrity hash over all receipt fields except receiptHash, in the fixed order below;
    /// list fields are sorted and newline-joined; hash fields are normalized.</summary>
    public static string ComputeIntegrityHash(VerificationReceipt receipt)
    {
        List<string> fields = new()
        {
            receipt.SchemaVersion,
            receipt.ObligationId,
            receipt.Repository,
            receipt.Commit,
            EvidenceHashing.NormalizeHash(receipt.IntentSha256),
            EvidenceHashing.NormalizeHash(receipt.ContractSha256),
            EvidenceHashing.NormalizeHash(receipt.TestsSha256),
            EvidenceHashing.NormalizeHash(receipt.ImplementationSha256),
            EvidenceHashing.NormalizeHash(receipt.ConfigurationSha256),
            EvidenceHashing.NormalizeHash(receipt.DependencySha256),
            EvidenceHashing.NormalizeHash(receipt.SpecTreeRootSha256),
            receipt.BackendId,
            receipt.BackendVersion,
            EvidenceHashing.NormalizeHash(receipt.BackendImageDigest),
            EvidenceHashing.NormalizeHash(receipt.VerifierConfigurationSha256),
            receipt.CiProvider,
            receipt.CiRunId,
            receipt.CiRunAttempt,
            receipt.CiCheckRunId,
            receipt.CiRunUrl,
            receipt.Verdict,
            EvidenceHashing.NormalizeHash(receipt.OutputDigest),
            receipt.StartedAt,
            receipt.FinishedAt,
            receipt.ManifestPath,
            JoinSorted(receipt.AssumptionIds),
            receipt.TrustedBoundaryVersion,
            receipt.TrustedBoundarySize,
            JoinSorted(receipt.UnresolvedLimitations),
        };

        return EvidenceHashing.Sha256Hex(string.Join("\n", fields));
    }

    /// <summary>Deterministic serialization in the declared field order.</summary>
    public static string SerializeReceipt(VerificationReceipt receipt)
    {
        using MemoryStream stream = new MemoryStream();
        using Utf8JsonWriter writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteString("schemaVersion", receipt.SchemaVersion);
        writer.WriteString("obligationId", receipt.ObligationId);
        writer.WriteString("repository", receipt.Repository);
        writer.WriteString("commit", receipt.Commit);
        writer.WriteString("intentSha256", receipt.IntentSha256);
        writer.WriteString("contractSha256", receipt.ContractSha256);
        writer.WriteString("testsSha256", receipt.TestsSha256);
        writer.WriteString("implementationSha256", receipt.ImplementationSha256);
        writer.WriteString("configurationSha256", receipt.ConfigurationSha256);
        writer.WriteString("dependencySha256", receipt.DependencySha256);
        writer.WriteString("specTreeRootSha256", receipt.SpecTreeRootSha256);
        writer.WriteString("backendId", receipt.BackendId);
        writer.WriteString("backendVersion", receipt.BackendVersion);
        writer.WriteString("backendImageDigest", receipt.BackendImageDigest);
        writer.WriteString("verifierConfigurationSha256", receipt.VerifierConfigurationSha256);
        writer.WriteString("ciProvider", receipt.CiProvider);
        writer.WriteString("ciRunId", receipt.CiRunId);
        writer.WriteString("ciRunAttempt", receipt.CiRunAttempt);
        writer.WriteString("ciCheckRunId", receipt.CiCheckRunId);
        writer.WriteString("ciRunUrl", receipt.CiRunUrl);
        writer.WriteString("verdict", receipt.Verdict);
        writer.WriteString("outputDigest", receipt.OutputDigest);
        writer.WriteString("startedAt", receipt.StartedAt);
        writer.WriteString("finishedAt", receipt.FinishedAt);
        writer.WriteString("receiptHash", receipt.ReceiptHash);
        writer.WriteString("manifestPath", receipt.ManifestPath);
        writer.WriteStartArray("assumptionIds");
        foreach (string assumptionId in receipt.AssumptionIds)
        {
            writer.WriteStringValue(assumptionId);
        }

        writer.WriteEndArray();
        writer.WriteString("trustedBoundaryVersion", receipt.TrustedBoundaryVersion);
        writer.WriteString("trustedBoundarySize", receipt.TrustedBoundarySize);
        writer.WriteStartArray("unresolvedLimitations");
        foreach (string limitation in receipt.UnresolvedLimitations)
        {
            writer.WriteStringValue(limitation);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        writer.Dispose();
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string JoinSorted(IReadOnlyList<string> values)
    {
        List<string> sorted = new(values);
        sorted.Sort(StringComparer.Ordinal);
        return string.Join("\n", sorted);
    }

    private static VerificationReceipt? ParseReceipt(JsonElement element, List<string> errors)
    {
        if (!JsonParsing.IsObject(element, "receipt", errors)
            || !JsonParsing.RejectUnknown(element, ReceiptProperties, "receipt", errors)
            || !JsonParsing.RequireAll(element, ReceiptProperties, "receipt", errors))
        {
            return null;
        }

        string? schemaVersion = JsonParsing.ReadString(element, "schemaVersion", "receipt.schemaVersion", errors);
        if (schemaVersion is null || !string.Equals(schemaVersion, SchemaVersion, StringComparison.Ordinal))
        {
            errors.Add($"receipt.schemaVersion must be '{SchemaVersion}' but was '{schemaVersion ?? "<missing>"}'.");
            return null;
        }

        string? obligationId = JsonParsing.ReadString(element, "obligationId", "receipt.obligationId", errors);
        string? repository = JsonParsing.ReadString(element, "repository", "receipt.repository", errors);
        string? commit = JsonParsing.ReadString(element, "commit", "receipt.commit", errors);
        string? intentSha256 = JsonParsing.ReadString(element, "intentSha256", "receipt.intentSha256", errors);
        string? contractSha256 = JsonParsing.ReadString(element, "contractSha256", "receipt.contractSha256", errors);
        string? testsSha256 = JsonParsing.ReadString(element, "testsSha256", "receipt.testsSha256", errors);
        string? implementationSha256 = JsonParsing.ReadString(element, "implementationSha256", "receipt.implementationSha256", errors);
        string? configurationSha256 = JsonParsing.ReadString(element, "configurationSha256", "receipt.configurationSha256", errors);
        string? dependencySha256 = JsonParsing.ReadString(element, "dependencySha256", "receipt.dependencySha256", errors);
        string? specTreeRootSha256 = JsonParsing.ReadString(element, "specTreeRootSha256", "receipt.specTreeRootSha256", errors);
        string? backendId = JsonParsing.ReadString(element, "backendId", "receipt.backendId", errors);
        string? backendVersion = JsonParsing.ReadString(element, "backendVersion", "receipt.backendVersion", errors);
        string? backendImageDigest = JsonParsing.ReadString(element, "backendImageDigest", "receipt.backendImageDigest", errors);
        string? verifierConfigurationSha256 = JsonParsing.ReadString(element, "verifierConfigurationSha256", "receipt.verifierConfigurationSha256", errors);
        string? ciProvider = JsonParsing.ReadString(element, "ciProvider", "receipt.ciProvider", errors);
        string? ciRunId = JsonParsing.ReadString(element, "ciRunId", "receipt.ciRunId", errors);
        string? ciRunAttempt = JsonParsing.ReadString(element, "ciRunAttempt", "receipt.ciRunAttempt", errors);
        string? ciCheckRunId = JsonParsing.ReadString(element, "ciCheckRunId", "receipt.ciCheckRunId", errors);
        string? ciRunUrl = JsonParsing.ReadString(element, "ciRunUrl", "receipt.ciRunUrl", errors);
        string? verdict = JsonParsing.ReadString(element, "verdict", "receipt.verdict", errors);
        string? outputDigest = JsonParsing.ReadString(element, "outputDigest", "receipt.outputDigest", errors);
        string? startedAt = JsonParsing.ReadString(element, "startedAt", "receipt.startedAt", errors);
        string? finishedAt = JsonParsing.ReadString(element, "finishedAt", "receipt.finishedAt", errors);
        string? receiptHash = JsonParsing.ReadString(element, "receiptHash", "receipt.receiptHash", errors);
        string? manifestPath = JsonParsing.ReadString(element, "manifestPath", "receipt.manifestPath", errors);
        IReadOnlyList<string>? assumptionIds = JsonParsing.ReadStringArray(element, "assumptionIds", "receipt.assumptionIds", errors);
        string? trustedBoundaryVersion = JsonParsing.ReadString(element, "trustedBoundaryVersion", "receipt.trustedBoundaryVersion", errors);
        string? trustedBoundarySize = JsonParsing.ReadString(element, "trustedBoundarySize", "receipt.trustedBoundarySize", errors);
        IReadOnlyList<string>? unresolvedLimitations = JsonParsing.ReadStringArray(element, "unresolvedLimitations", "receipt.unresolvedLimitations", errors);
        if (obligationId is null || repository is null || commit is null || intentSha256 is null
            || contractSha256 is null || testsSha256 is null || implementationSha256 is null
            || configurationSha256 is null || dependencySha256 is null || specTreeRootSha256 is null
            || backendId is null || backendVersion is null || backendImageDigest is null
            || verifierConfigurationSha256 is null || ciProvider is null || ciRunId is null
            || ciRunAttempt is null || ciCheckRunId is null || ciRunUrl is null || verdict is null
            || outputDigest is null || startedAt is null || finishedAt is null || receiptHash is null
            || manifestPath is null || assumptionIds is null || trustedBoundaryVersion is null
            || trustedBoundarySize is null || unresolvedLimitations is null)
        {
            return null;
        }

        if (TryGetVerdict(verdict) is null)
        {
            errors.Add("receipt.verdict must be 'proved', 'refuted', 'inconclusive' or 'error'.");
            return null;
        }

        return new VerificationReceipt(
            schemaVersion,
            obligationId,
            repository,
            commit,
            intentSha256,
            contractSha256,
            testsSha256,
            implementationSha256,
            configurationSha256,
            dependencySha256,
            specTreeRootSha256,
            backendId,
            backendVersion,
            backendImageDigest,
            verifierConfigurationSha256,
            ciProvider,
            ciRunId,
            ciRunAttempt,
            ciCheckRunId,
            ciRunUrl,
            verdict,
            outputDigest,
            startedAt,
            finishedAt,
            receiptHash,
            manifestPath,
            assumptionIds,
            trustedBoundaryVersion,
            trustedBoundarySize,
            unresolvedLimitations);
    }
}