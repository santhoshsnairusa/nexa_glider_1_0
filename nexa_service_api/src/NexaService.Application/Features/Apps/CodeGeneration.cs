using System.Globalization;
using System.Text.RegularExpressions;

namespace NexaService.Application.Features.Apps;

public interface ICodeSequenceGenerator
{
    Task<int> AllocateNextAsync(string scopeKey, string typeKey, int minExistingValue, CancellationToken cancellationToken);
}

public static class PackageCodeGenerator
{
    public const string PackageTypeLookupCategory = "PACKAGE_TIER";

    private static readonly Dictionary<string, string> PackageTypeShortCodes = new(StringComparer.Ordinal)
    {
        ["BASIC"] = "BSC",
        ["ADVANCED"] = "ADV",
        ["PREMIUM"] = "PRM",
        ["ENTERPRISE"] = "ENT",
        ["CUSTOM"] = "CST",
        ["STARTER"] = "STR",
        ["STANDARD"] = "STD",
        ["PROFESSIONAL"] = "PRO",
        ["FREE"] = "FRE",
        ["TRIAL"] = "TRL"
    };

    public static string NormalizeApplicationCode(string applicationCode)
    {
        if (string.IsNullOrWhiteSpace(applicationCode))
            return string.Empty;

        var upper = applicationCode.Trim().ToUpperInvariant();
        var cleaned = Regex.Replace(upper, @"[^A-Z0-9-]+", "_");
        return Regex.Replace(cleaned, @"_+", "_").Trim('_');
    }

    public static string ResolvePackageTypeCode(string? lookupCode)
    {
        var normalized = (lookupCode ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalized))
            return string.Empty;

        if (PackageTypeShortCodes.TryGetValue(normalized, out var shortCode))
            return shortCode;

        var alphanumeric = new string(normalized.Where(char.IsLetterOrDigit).ToArray());
        if (alphanumeric.Length is >= 2 and <= 4)
            return alphanumeric;
        if (alphanumeric.Length > 4)
            return alphanumeric[..3];

        return alphanumeric;
    }

    public static string BuildPrefix(string applicationCode, string packageTypeCode)
    {
        var appSegment = NormalizeApplicationCode(applicationCode);
        var typeSegment = ResolvePackageTypeCode(packageTypeCode);
        return $"PKG_{appSegment}_{typeSegment}_";
    }

    public static string FormatCode(string applicationCode, string packageTypeCode, int sequence)
    {
        if (sequence < 1)
            throw new ArgumentOutOfRangeException(nameof(sequence), "Sequence must be at least 1.");

        var prefix = BuildPrefix(applicationCode, packageTypeCode);
        return $"{prefix}{sequence.ToString("D4", CultureInfo.InvariantCulture)}";
    }

    public static int ExtractMaxSequence(string prefix, IEnumerable<string> existingCodes)
    {
        if (string.IsNullOrWhiteSpace(prefix))
            return 0;

        var normalizedPrefix = prefix.Trim().ToUpperInvariant();
        var max = 0;

        foreach (var existing in existingCodes)
        {
            if (string.IsNullOrWhiteSpace(existing))
                continue;

            var candidate = existing.Trim().ToUpperInvariant();
            if (!candidate.StartsWith(normalizedPrefix, StringComparison.Ordinal))
                continue;

            var suffix = candidate[normalizedPrefix.Length..];
            if (int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > max)
                max = parsed;
        }

        return max;
    }
}
