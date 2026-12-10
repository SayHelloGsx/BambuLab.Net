using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace MiHome.Sdk.Crypto;

/// <summary>
/// Xiaomi MIoT RC4 stream cipher variant that discards the first 1024 keystream bytes.
/// </summary>
public sealed class Rc4Cipher
{
    private readonly byte[] _s = new byte[256];
    private int _i;
    private int _j;

    public Rc4Cipher(ReadOnlySpan<byte> key, bool drop1024 = true)
    {
        if (key.IsEmpty)
        {
            throw new ArgumentException("RC4 key must not be empty.", nameof(key));
        }

        for (var k = 0; k < 256; k++)
        {
            _s[k] = (byte)k;
        }

        var j = 0;
        for (var i = 0; i < 256; i++)
        {
            j = (j + _s[i] + key[i % key.Length]) & 0xFF;
            (_s[i], _s[j]) = (_s[j], _s[i]);
        }

        if (drop1024)
        {
            Span<byte> discard = stackalloc byte[1024];
            TransformInPlace(discard);
        }
    }

    public byte[] Transform(ReadOnlySpan<byte> input)
    {
        var output = input.ToArray();
        TransformInPlace(output);
        return output;
    }

    public void TransformInPlace(Span<byte> buffer)
    {
        for (var k = 0; k < buffer.Length; k++)
        {
            _i = (_i + 1) & 0xFF;
            _j = (_j + _s[_i]) & 0xFF;
            (_s[_i], _s[_j]) = (_s[_j], _s[_i]);
            var keyByte = _s[(_s[_i] + _s[_j]) & 0xFF];
            buffer[k] ^= keyByte;
        }
    }
}

public static class MiHomeCrypto
{
    private const string ClientIdAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public static string GenerateDeviceId(int length = 13)
    {
        Span<char> chars = stackalloc char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = ClientIdAlphabet[RandomNumberGenerator.GetInt32(ClientIdAlphabet.Length)];
        }

        return new string(chars);
    }

    public static string CalculateNonce(DateTimeOffset? nowUtc = null)
    {
        Span<byte> buffer = stackalloc byte[12];
        RandomNumberGenerator.Fill(buffer[..8]);
        var epochMinutes = (int)((nowUtc ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() / 60);
        BinaryPrimitives.WriteInt32BigEndian(buffer[8..], epochMinutes);
        return Convert.ToBase64String(buffer);
    }

    public static string ComputeSignedNonce(string ssecurityBase64, string nonceBase64)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ssecurityBase64);
        ArgumentException.ThrowIfNullOrWhiteSpace(nonceBase64);

        var secretBytes = Convert.FromBase64String(ssecurityBase64);
        var nonceBytes = Convert.FromBase64String(nonceBase64);

        var combined = new byte[secretBytes.Length + nonceBytes.Length];
        Buffer.BlockCopy(secretBytes, 0, combined, 0, secretBytes.Length);
        Buffer.BlockCopy(nonceBytes, 0, combined, secretBytes.Length, nonceBytes.Length);

        var hash = SHA256.HashData(combined);
        return Convert.ToBase64String(hash);
    }

    public static string EncryptRc4(string signedNonceBase64, string plainText)
    {
        var key = Convert.FromBase64String(signedNonceBase64);
        var cipher = new Rc4Cipher(key, drop1024: true);
        var encrypted = cipher.Transform(Encoding.UTF8.GetBytes(plainText));
        return Convert.ToBase64String(encrypted);
    }

    public static string DecryptRc4(string signedNonceBase64, string cipherBase64)
    {
        var key = Convert.FromBase64String(signedNonceBase64);
        var cipherBytes = Convert.FromBase64String(cipherBase64.Trim());
        var cipher = new Rc4Cipher(key, drop1024: true);
        var decryptedBytes = cipher.Transform(cipherBytes);

        // Xiaomi MIoT occasionally returns GZip-compressed UTF-8 bytes inside the RC4 envelope
        if (decryptedBytes.Length >= 2 && decryptedBytes[0] == 0x1F && decryptedBytes[1] == 0x8B)
        {
            using var ms = new MemoryStream(decryptedBytes);
            using var gz = new GZipStream(ms, CompressionMode.Decompress);
            using var sr = new StreamReader(gz, Encoding.UTF8);
            return sr.ReadToEnd();
        }

        return Encoding.UTF8.GetString(decryptedBytes);
    }

    public static string ComputeSha1Signature(
        string httpMethod,
        string urlOrPath,
        IEnumerable<KeyValuePair<string, string>> parameters,
        string signedNonceBase64)
    {
        var normalizedPath = NormalizeMiotSignPath(urlOrPath);
        var parts = new List<string>(8)
        {
            httpMethod.ToUpperInvariant(),
            normalizedPath
        };

        foreach (var kv in parameters)
        {
            parts.Add($"{kv.Key}={kv.Value}");
        }

        parts.Add(signedNonceBase64);
        var raw = string.Join("&", parts);
        var hash = SHA1.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToBase64String(hash);
    }

    public static (Dictionary<string, string> FormFields, string SignedNonce) BuildEncryptedFormPayload(
        string httpMethod,
        string urlOrPath,
        string jsonData,
        string ssecurityBase64,
        string? explicitNonceBase64 = null)
    {
        var nonce = string.IsNullOrWhiteSpace(explicitNonceBase64)
            ? CalculateNonce()
            : explicitNonceBase64!;
        var signedNonce = ComputeSignedNonce(ssecurityBase64, nonce);

        var ordered = new List<KeyValuePair<string, string>>(4)
        {
            new("data", jsonData)
        };

        var rc4HashPlain = ComputeSha1Signature(httpMethod, urlOrPath, ordered, signedNonce);
        ordered.Add(new KeyValuePair<string, string>("rc4_hash__", rc4HashPlain));

        var encryptedPairs = new List<KeyValuePair<string, string>>(ordered.Count);
        foreach (var kv in ordered)
        {
            encryptedPairs.Add(new KeyValuePair<string, string>(kv.Key, EncryptRc4(signedNonce, kv.Value)));
        }

        var signature = ComputeSha1Signature(httpMethod, urlOrPath, encryptedPairs, signedNonce);

        var form = new Dictionary<string, string>(5, StringComparer.Ordinal);
        foreach (var kv in encryptedPairs)
        {
            form[kv.Key] = kv.Value;
        }

        form["signature"] = signature;
        form["ssecurity"] = ssecurityBase64;
        form["_nonce"] = nonce;

        return (form, signedNonce);
    }

    public static string NormalizeMiotSignPath(string urlOrPath)
    {
        if (Uri.TryCreate(urlOrPath, UriKind.Absolute, out var uri))
        {
            urlOrPath = uri.AbsolutePath;
        }

        const string appPrefix = "/app/";
        var idx = urlOrPath.IndexOf(appPrefix, StringComparison.OrdinalIgnoreCase);
        if (idx >= 0)
        {
            return "/" + urlOrPath[(idx + appPrefix.Length)..].TrimStart('/');
        }

        return urlOrPath.StartsWith('/') ? urlOrPath : "/" + urlOrPath;
    }
}
