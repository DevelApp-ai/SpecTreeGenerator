using System.Security.Cryptography;
using System.Text;

namespace SpecTreeGenerator.Evidence;

/// <summary>Deterministic SHA-256 helpers used by evidence bindings and receipt integrity.</summary>
public static class EvidenceHashing
{
    /// <summary>Hex SHA-256 of the UTF-8 encoding of a text artifact.</summary>
    public static string Sha256Hex(string value)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>Strips an optional sha256: prefix and lower-cases a hash value.</summary>
    public static string NormalizeHash(string value)
    {
        if (value.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            return value["sha256:".Length..].ToLowerInvariant();
        }

        return value.ToLowerInvariant();
    }

    /// <summary>True when a value is a 64-character hexadecimal sha-256 digest, with or without prefix.</summary>
    public static bool IsSha256Hex(string value)
    {
        string normalized = NormalizeHash(value);
        if (normalized.Length != 64)
        {
            return false;
        }

        foreach (char c in normalized)
        {
            bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Order-independent aggregate: normalizes, sorts and joins the hashes, then hashes the join.</summary>
    public static string AggregateHash(IEnumerable<string> hashes)
    {
        List<string> normalized = new();
        foreach (string hash in hashes)
        {
            normalized.Add(NormalizeHash(hash));
        }

        normalized.Sort(StringComparer.Ordinal);
        return Sha256Hex(string.Join("\n", normalized));
    }
}