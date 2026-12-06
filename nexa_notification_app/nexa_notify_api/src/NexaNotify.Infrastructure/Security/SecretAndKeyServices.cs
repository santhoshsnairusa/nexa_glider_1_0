using System.Security.Cryptography;
using System.Text;
using NexaNotify.Application.Abstractions;

namespace NexaNotify.Infrastructure.Security;

public sealed class SecretProtectorOptions
{
    public string MasterKey { get; set; } = string.Empty;
}

/// <summary>
/// Server-side AES-256-GCM secret encryption for webhook signing secrets and SMTP credentials.
/// </summary>
public sealed class AesGcmSecretProtector : ISecretProtector
{
    private readonly byte[] key;

    public AesGcmSecretProtector(SecretProtectorOptions options)
    {
        var source = string.IsNullOrWhiteSpace(options.MasterKey)
            ? throw new InvalidOperationException("NOTIFY_SECRET_ENCRYPTION_KEY must be configured.")
            : options.MasterKey;
        key = SHA256.HashData(Encoding.UTF8.GetBytes(source));
    }

    public string Protect(string plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        var combined = new byte[nonce.Length + tag.Length + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherBytes, 0, combined, nonce.Length + tag.Length, cipherBytes.Length);
        return $"v1:{Convert.ToBase64String(combined)}";
    }

    public string Unprotect(string ciphertext)
    {
        if (!ciphertext.StartsWith("v1:", StringComparison.Ordinal))
            throw new InvalidOperationException("Unsupported secret ciphertext format.");

        var combined = Convert.FromBase64String(ciphertext[3..]);
        if (combined.Length < 28)
            throw new InvalidOperationException("Corrupted secret ciphertext.");

        var nonce = combined[..12];
        var tag = combined[12..28];
        var cipherBytes = combined[28..];
        var plainBytes = new byte[cipherBytes.Length];

        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, cipherBytes, tag, plainBytes);
        return Encoding.UTF8.GetString(plainBytes);
    }
}

public sealed class Sha256ApiKeyHasher : IApiKeyHasher
{
    private const string PrefixMarker = "nnk_";

    public (string PlainTextKey, string KeyPrefix, string KeyHash) GenerateKey()
    {
        var prefix = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        var plain = $"{PrefixMarker}{prefix}_{secret}";
        return (plain, prefix, ComputeHash(plain));
    }

    public string ComputeHash(string plainTextKey)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plainTextKey));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public string? ExtractPrefix(string plainTextKey)
    {
        if (string.IsNullOrWhiteSpace(plainTextKey) || !plainTextKey.StartsWith(PrefixMarker, StringComparison.Ordinal))
            return null;
        var rest = plainTextKey[PrefixMarker.Length..];
        var sep = rest.IndexOf('_');
        return sep <= 0 ? null : rest[..sep];
    }
}
