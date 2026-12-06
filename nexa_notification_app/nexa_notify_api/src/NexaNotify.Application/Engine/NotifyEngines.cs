using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NexaNotify.Application.Abstractions;
using NexaNotify.Application.Contracts;
using NexaNotify.Domain.Constants;
using NexaNotify.Domain.Entities;

namespace NexaNotify.Application.Engine;

/// <summary>
/// Validates JSON payloads against a practical subset of JSON Schema (type, required, properties,
/// enum, minLength, maxLength, minimum, maximum, nested objects/arrays).
/// </summary>
public static class PayloadSchemaValidator
{
    public static IReadOnlyCollection<string> Validate(JsonElement schema, JsonElement payload)
    {
        var errors = new List<string>();
        if (schema.ValueKind != JsonValueKind.Object)
            return errors;

        ValidateNode(schema, payload, "$", errors);
        return errors;
    }

    private static void ValidateNode(JsonElement schema, JsonElement value, string path, List<string> errors)
    {
        if (schema.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
        {
            var expected = typeProp.GetString();
            if (!MatchesType(expected, value))
            {
                errors.Add($"{path}: expected type '{expected}', got '{value.ValueKind}'.");
                return;
            }
        }

        if (schema.TryGetProperty("enum", out var enumProp) && enumProp.ValueKind == JsonValueKind.Array)
        {
            var matched = enumProp.EnumerateArray().Any(item => JsonElementEquals(item, value));
            if (!matched)
                errors.Add($"{path}: value is not in allowed enum values.");
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString() ?? string.Empty;
            if (schema.TryGetProperty("minLength", out var minLen) && minLen.TryGetInt32(out var min) && text.Length < min)
                errors.Add($"{path}: string length {text.Length} is less than minLength {min}.");
            if (schema.TryGetProperty("maxLength", out var maxLen) && maxLen.TryGetInt32(out var max) && text.Length > max)
                errors.Add($"{path}: string length {text.Length} exceeds maxLength {max}.");
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var num))
        {
            if (schema.TryGetProperty("minimum", out var minProp) && minProp.TryGetDecimal(out var minVal) && num < minVal)
                errors.Add($"{path}: value {num} is less than minimum {minVal}.");
            if (schema.TryGetProperty("maximum", out var maxProp) && maxProp.TryGetDecimal(out var maxVal) && num > maxVal)
                errors.Add($"{path}: value {num} exceeds maximum {maxVal}.");
        }

        if (value.ValueKind == JsonValueKind.Object)
        {
            if (schema.TryGetProperty("required", out var reqProp) && reqProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var req in reqProp.EnumerateArray())
                {
                    var key = req.GetString();
                    if (string.IsNullOrWhiteSpace(key)) continue;
                    if (!value.TryGetProperty(key, out var propVal) || propVal.ValueKind == JsonValueKind.Null)
                        errors.Add($"{path}.{key}: required property is missing.");
                }
            }

            if (schema.TryGetProperty("properties", out var propsProp) && propsProp.ValueKind == JsonValueKind.Object)
            {
                foreach (var propSchema in propsProp.EnumerateObject())
                {
                    if (value.TryGetProperty(propSchema.Name, out var propVal) && propVal.ValueKind != JsonValueKind.Null)
                        ValidateNode(propSchema.Value, propVal, $"{path}.{propSchema.Name}", errors);
                }
            }
        }

        if (value.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out var itemsSchema) && itemsSchema.ValueKind == JsonValueKind.Object)
        {
            var idx = 0;
            foreach (var item in value.EnumerateArray())
            {
                ValidateNode(itemsSchema, item, $"{path}[{idx}]", errors);
                idx++;
            }
        }
    }

    private static bool MatchesType(string? expected, JsonElement value) => expected switch
    {
        "object" => value.ValueKind == JsonValueKind.Object,
        "array" => value.ValueKind == JsonValueKind.Array,
        "string" => value.ValueKind == JsonValueKind.String,
        "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "number" => value.ValueKind == JsonValueKind.Number,
        "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        "null" => value.ValueKind == JsonValueKind.Null,
        _ => true
    };

    internal static bool JsonElementEquals(JsonElement left, JsonElement right)
    {
        if (left.ValueKind == JsonValueKind.Number && right.ValueKind == JsonValueKind.Number &&
            left.TryGetDecimal(out var ld) && right.TryGetDecimal(out var rd))
            return ld == rd;

        if (left.ValueKind == JsonValueKind.String && right.ValueKind == JsonValueKind.String)
            return string.Equals(left.GetString(), right.GetString(), StringComparison.OrdinalIgnoreCase);

        return left.ToString().Equals(right.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Declarative condition evaluator (zero script execution). All conditions in a rule are AND-combined.
/// </summary>
public static class RuleConditionEvaluator
{
    public static bool EvaluateAll(IReadOnlyCollection<RuleConditionSpec> conditions, JsonElement payload)
    {
        if (conditions.Count == 0) return true;
        foreach (var condition in conditions)
        {
            if (!Evaluate(condition, payload))
                return false;
        }
        return true;
    }

    public static bool TryResolvePath(JsonElement root, string fieldPath, out JsonElement resolved)
    {
        resolved = root;
        if (string.IsNullOrWhiteSpace(fieldPath)) return false;

        foreach (var segment in fieldPath.Trim().Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            if (resolved.ValueKind != JsonValueKind.Object || !resolved.TryGetProperty(segment, out var next))
            {
                resolved = default;
                return false;
            }
            resolved = next;
        }
        return true;
    }

    private static bool Evaluate(RuleConditionSpec condition, JsonElement payload)
    {
        var op = condition.Operator.Trim();
        var exists = TryResolvePath(payload, condition.Field, out var actual) && actual.ValueKind != JsonValueKind.Null;

        if (string.Equals(op, NotifyConstants.ConditionOperators.Exists, StringComparison.OrdinalIgnoreCase))
        {
            var expectedExists = condition.Value is null || condition.Value.Value.ValueKind != JsonValueKind.False;
            return exists == expectedExists;
        }

        if (!exists || condition.Value is null)
            return false;

        var expected = condition.Value.Value;

        if (string.Equals(op, NotifyConstants.ConditionOperators.Eq, StringComparison.OrdinalIgnoreCase))
            return PayloadSchemaValidator.JsonElementEquals(actual, expected);

        if (string.Equals(op, NotifyConstants.ConditionOperators.Neq, StringComparison.OrdinalIgnoreCase))
            return !PayloadSchemaValidator.JsonElementEquals(actual, expected);

        if (string.Equals(op, NotifyConstants.ConditionOperators.Contains, StringComparison.OrdinalIgnoreCase))
        {
            if (actual.ValueKind == JsonValueKind.String)
                return (actual.GetString() ?? string.Empty).Contains(expected.ToString(), StringComparison.OrdinalIgnoreCase);
            if (actual.ValueKind == JsonValueKind.Array)
                return actual.EnumerateArray().Any(item => PayloadSchemaValidator.JsonElementEquals(item, expected));
            return false;
        }

        if (string.Equals(op, NotifyConstants.ConditionOperators.StartsWith, StringComparison.OrdinalIgnoreCase))
            return actual.ValueKind == JsonValueKind.String &&
                   (actual.GetString() ?? string.Empty).StartsWith(expected.ToString(), StringComparison.OrdinalIgnoreCase);

        if (string.Equals(op, NotifyConstants.ConditionOperators.In, StringComparison.OrdinalIgnoreCase))
        {
            if (expected.ValueKind == JsonValueKind.Array)
                return expected.EnumerateArray().Any(item => PayloadSchemaValidator.JsonElementEquals(actual, item));
            var csv = expected.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return csv.Any(item => string.Equals(item, actual.ToString(), StringComparison.OrdinalIgnoreCase));
        }

        if (TryGetDecimal(actual, out var actualNum) && TryGetDecimal(expected, out var expectedNum))
        {
            return op.ToLowerInvariant() switch
            {
                NotifyConstants.ConditionOperators.Gt => actualNum > expectedNum,
                NotifyConstants.ConditionOperators.Gte => actualNum >= expectedNum,
                NotifyConstants.ConditionOperators.Lt => actualNum < expectedNum,
                NotifyConstants.ConditionOperators.Lte => actualNum <= expectedNum,
                _ => false
            };
        }

        return false;
    }

    private static bool TryGetDecimal(JsonElement el, out decimal value)
    {
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out value))
            return true;
        if (el.ValueKind == JsonValueKind.String && decimal.TryParse(el.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out value))
            return true;
        value = 0;
        return false;
    }
}

public static partial class TemplateRenderer
{
    [GeneratedRegex(@"\{\{\s*([a-zA-Z0-9_.-]+)\s*\}\}", RegexOptions.Compiled)]
    private static partial Regex PlaceholderRegex();

    public static string Render(string? template, JsonElement payload, bool htmlEncode = false)
    {
        if (string.IsNullOrEmpty(template)) return string.Empty;

        return PlaceholderRegex().Replace(template, match =>
        {
            var path = match.Groups[1].Value;
            if (!RuleConditionEvaluator.TryResolvePath(payload, path, out var resolved) || resolved.ValueKind == JsonValueKind.Null)
                return string.Empty;

            var raw = resolved.ValueKind == JsonValueKind.String
                ? resolved.GetString() ?? string.Empty
                : resolved.ToString();

            return htmlEncode ? WebUtility.HtmlEncode(raw) : raw;
        });
    }
}

public sealed class WebhookSignatureService : IWebhookSignatureService
{
    public string ComputeSignature(string secret, long unixTimestampSeconds, string rawBody)
    {
        var signedPayload = $"{unixTimestampSeconds}.{rawBody}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(signedPayload));
        var hex = Convert.ToHexString(hash).ToLowerInvariant();
        return $"t={unixTimestampSeconds},v1={hex}";
    }

    public bool VerifySignature(string secret, string signatureHeader, string rawBody, TimeSpan? tolerance = null, DateTimeOffset? nowUtc = null)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signatureHeader))
            return false;

        long? timestamp = null;
        string? providedV1 = null;

        foreach (var part in signatureHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = part.Split('=', 2, StringSplitOptions.TrimEntries);
            if (kv.Length != 2) continue;
            if (kv[0] == "t" && long.TryParse(kv[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var ts))
                timestamp = ts;
            else if (kv[0] == "v1")
                providedV1 = kv[1];
        }

        if (timestamp is null || string.IsNullOrWhiteSpace(providedV1))
            return false;

        var maxDrift = tolerance ?? TimeSpan.FromMinutes(5);
        var current = nowUtc ?? DateTimeOffset.UtcNow;
        var drift = Math.Abs(current.ToUnixTimeSeconds() - timestamp.Value);
        if (drift > maxDrift.TotalSeconds)
            return false;

        var expectedHeader = ComputeSignature(secret, timestamp.Value, rawBody);
        var expectedV1 = expectedHeader.Split("v1=")[1];

        var providedBytes = Encoding.UTF8.GetBytes(providedV1.ToLowerInvariant());
        var expectedBytes = Encoding.UTF8.GetBytes(expectedV1);
        return providedBytes.Length == expectedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}

public sealed class WebhookDestinationValidatorOptions
{
    public bool AllowInsecureHttpInDevelopment { get; set; }
    public bool AllowLoopbackForTesting { get; set; }
}

public sealed class WebhookDestinationValidator : IWebhookDestinationValidator
{
    private readonly WebhookDestinationValidatorOptions options;

    public WebhookDestinationValidator(WebhookDestinationValidatorOptions? options = null)
    {
        this.options = options ?? new WebhookDestinationValidatorOptions();
    }

    public async Task<NotifyResult<Uri>> ValidateAsync(string endpointUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(endpointUrl))
            return NotifyResult<Uri>.Fail("INVALID_WEBHOOK_URL", "Webhook destination URL is required.");

        if (!Uri.TryCreate(endpointUrl.Trim(), UriKind.Absolute, out var uri))
            return NotifyResult<Uri>.Fail("INVALID_WEBHOOK_URL", "Webhook destination must be an absolute URL.");

        if (!string.IsNullOrEmpty(uri.UserInfo))
            return NotifyResult<Uri>.Fail("INVALID_WEBHOOK_URL", "Embedded credentials in webhook URLs are forbidden.");

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            var allowHttp = options.AllowInsecureHttpInDevelopment &&
                            string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);
            if (!allowHttp)
                return NotifyResult<Uri>.Fail("INSECURE_WEBHOOK_URL", "Webhook destinations must use HTTPS.");
        }

        var host = uri.DnsSafeHost.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(host))
            return NotifyResult<Uri>.Fail("INVALID_WEBHOOK_URL", "Webhook host is missing.");

        if (!options.AllowLoopbackForTesting)
        {
            if (host is "localhost" or "127.0.0.1" or "::1" or "0.0.0.0" or "host.docker.internal" ||
                host.EndsWith(".local", StringComparison.Ordinal) ||
                host.EndsWith(".internal", StringComparison.Ordinal))
            {
                return NotifyResult<Uri>.Fail("SSRF_BLOCKED", "Local, internal, or metadata webhook hosts are forbidden.");
            }

            if (IPAddress.TryParse(host, out var directIp))
            {
                if (IsBlockedIpAddress(directIp))
                    return NotifyResult<Uri>.Fail("SSRF_BLOCKED", "Private, loopback, or link-local IP destinations are forbidden.");
            }
            else
            {
                try
                {
                    var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
                    if (addresses.Any(IsBlockedIpAddress))
                        return NotifyResult<Uri>.Fail("SSRF_BLOCKED", "Webhook hostname resolves to a private or restricted IP address.");
                }
                catch (SocketException)
                {
                    // Allow saving valid public hostnames in offline/sandboxed environments where DNS is unreachable,
                    // while still enforcing host-name & IP-literal blocks above and re-checking at dispatch time.
                }
            }
        }

        return NotifyResult<Uri>.Ok(uri);
    }

    public static bool IsBlockedIpAddress(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any) || ip.Equals(IPAddress.None))
            return true;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            if (b[0] == 10) return true;                                  // 10.0.0.0/8
            if (b[0] == 127) return true;                                 // 127.0.0.0/8
            if (b[0] == 0) return true;                                   // 0.0.0.0/8
            if (b[0] == 169 && b[1] == 254) return true;                  // 169.254.0.0/16 (cloud metadata)
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;     // 172.16.0.0/12
            if (b[0] == 192 && b[1] == 168) return true;                  // 192.168.0.0/16
            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return true;    // 100.64.0.0/10 CGNAT
            if (b[0] >= 224) return true;                                 // Multicast / reserved
            return false;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast) return true;
            var b = ip.GetAddressBytes();
            if ((b[0] & 0xfe) == 0xfc) return true;                       // fc00::/7 Unique Local
            return false;
        }

        return true;
    }
}

public static class QuietHoursEvaluator
{
    public static bool IsSuppressed(UserPreference? preference, string actionType, string category, DateTime utcNow)
    {
        if (preference is null) return false;

        if (string.Equals(actionType, NotifyConstants.ActionTypes.Email, StringComparison.OrdinalIgnoreCase) && !preference.EmailEnabled)
            return true;
        if (string.Equals(actionType, NotifyConstants.ActionTypes.Toast, StringComparison.OrdinalIgnoreCase) && !preference.ToastEnabled)
            return true;
        if (string.Equals(actionType, NotifyConstants.ActionTypes.Inbox, StringComparison.OrdinalIgnoreCase) && !preference.InAppEnabled)
            return true;

        try
        {
            var muted = JsonSerializer.Deserialize<string[]>(preference.MutedCategoriesJson) ?? Array.Empty<string>();
            if (muted.Any(m => string.Equals(m, category, StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        catch { /* ignore malformed list */ }

        // Quiet hours apply to interruptive channels (Email, Toast); durable inbox notifications still persist silently
        if (!preference.QuietHoursEnabled ||
            string.Equals(actionType, NotifyConstants.ActionTypes.Inbox, StringComparison.OrdinalIgnoreCase))
            return false;

        if (!TimeOnly.TryParseExact(preference.QuietHoursStart, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
            !TimeOnly.TryParseExact(preference.QuietHoursEnd, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
            return false;

        TimeZoneInfo tz;
        try { tz = TimeZoneInfo.FindSystemTimeZoneById(preference.TimeZoneId); }
        catch { tz = TimeZoneInfo.Utc; }

        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), tz);
        var current = TimeOnly.FromDateTime(localNow);

        return start <= end
            ? current >= start && current < end
            : current >= start || current < end;
    }
}
