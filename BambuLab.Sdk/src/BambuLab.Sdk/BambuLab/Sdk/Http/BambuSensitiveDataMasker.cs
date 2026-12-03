using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BambuLab.Sdk.Http;

/// <summary>
/// Redacts tokens, passwords, verification codes, printer access codes, and signed URL secrets
/// from Bambu Lab Cloud HTTP headers, URIs, and JSON/text payloads before logging.
/// </summary>
public static class BambuSensitiveDataMasker
{
    private const string FullMask = "******";

    private static readonly HashSet<string> TokenJsonKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "accesstoken",
        "refreshtoken",
        "token",
        "idtoken",
        "tfakey",
        "authtoken",
        "securitytoken",
        "mqtttoken",
        "sessiontoken"
    };

    private static readonly HashSet<string> FullSecretJsonKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "password",
        "passwd",
        "pwd",
        "newpassword",
        "oldpassword",
        "secret",
        "clientsecret",
        "appsecret",
        "privatekey",
        "tfacode",
        "verificationcode",
        "verifycode",
        "smscode",
        "emailcode",
        "otp",
        "devaccesscode",
        "accesscode",
        "lanaccesscode",
        "ttcode",
        "devpasswd"
    };

    private static readonly HashSet<string> SensitiveQueryKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "token",
        "access_token",
        "accesstoken",
        "refresh_token",
        "refreshtoken",
        "password",
        "passwd",
        "secret",
        "code",
        "tfaCode",
        "tfaKey",
        "signature",
        "sig",
        "x-amz-signature",
        "x-amz-security-token",
        "x-amz-credential",
        "ossaccesskeyid",
        "auth_key",
        "apikey",
        "api_key"
    };

    private static readonly Regex JwtPattern = new(
        @"eyJ[A-Za-z0-9_\-]{10,}\.eyJ[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{10,}",
        RegexOptions.Compiled);

    private static readonly Regex BearerPattern = new(
        @"(?i)\b(Bearer|Basic)\s+([A-Za-z0-9\-._~+/]+=*)",
        RegexOptions.Compiled);

    private static readonly Regex FallbackJsonSecretPattern = new(
        @"(?i)""(access_?token|refresh_?token|id_?token|tfa_?key|tfa_?code|password|passwd|pwd|secret|verification_?code|verify_?code|sms_?code|email_?code|dev_?access_?code|access_?code)""\s*:\s*""([^""]*)""",
        RegexOptions.Compiled);

    public static string MaskToken(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (string.IsNullOrWhiteSpace(value) || value.Length <= 16)
        {
            return FullMask;
        }

        return $"{value[..4]}****{value[^4..]}";
    }

    public static string MaskSecret(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return FullMask;
    }

    public static string MaskUri(Uri? uri)
    {
        if (uri == null)
        {
            return string.Empty;
        }

        if (!uri.IsAbsoluteUri)
        {
            return MaskUriString(uri.OriginalString);
        }

        var builder = new UriBuilder(uri);
        if (uri.IsDefaultPort)
        {
            builder.Port = -1;
        }

        if (!string.IsNullOrEmpty(builder.Password))
        {
            builder.Password = FullMask;
        }

        if (!string.IsNullOrEmpty(uri.Query))
        {
            var rawQuery = uri.Query.TrimStart('?');
            var parts = rawQuery.Split('&', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < parts.Length; i++)
            {
                var eqIndex = parts[i].IndexOf('=');
                if (eqIndex <= 0)
                {
                    continue;
                }

                var rawKey = parts[i][..eqIndex];
                var decodedKey = Uri.UnescapeDataString(rawKey);
                if (SensitiveQueryKeys.Contains(decodedKey))
                {
                    var rawVal = parts[i][(eqIndex + 1)..];
                    parts[i] = $"{rawKey}={(string.IsNullOrEmpty(rawVal) ? string.Empty : FullMask)}";
                }
            }

            builder.Query = string.Join("&", parts);
        }

        return builder.Uri.AbsoluteUri;
    }

    public static string MaskUriString(string rawUri)
    {
        if (string.IsNullOrWhiteSpace(rawUri))
        {
            return string.Empty;
        }

        if (Uri.TryCreate(rawUri, UriKind.Absolute, out var parsed) &&
            (parsed.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) ||
             parsed.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ||
             parsed.Scheme.Equals("rtsps", StringComparison.OrdinalIgnoreCase) ||
             parsed.Scheme.Equals("rtsp", StringComparison.OrdinalIgnoreCase)))
        {
            return MaskUri(parsed);
        }

        var qIndex = rawUri.IndexOf('?');
        if (qIndex < 0)
        {
            return rawUri;
        }

        var pathPart = rawUri[..qIndex];
        var queryPart = rawUri[(qIndex + 1)..];
        var parts = queryPart.Split('&', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length; i++)
        {
            var eqIndex = parts[i].IndexOf('=');
            if (eqIndex <= 0)
            {
                continue;
            }

            var rawKey = parts[i][..eqIndex];
            if (SensitiveQueryKeys.Contains(Uri.UnescapeDataString(rawKey)))
            {
                parts[i] = $"{rawKey}={FullMask}";
            }
        }

        return $"{pathPart}?{string.Join("&", parts)}";
    }

    public static string FormatHeaders(HttpHeaders? headers, HttpContentHeaders? contentHeaders = null)
    {
        var entries = new List<string>();
        AppendMaskedHeaders(headers, entries);
        AppendMaskedHeaders(contentHeaders, entries);
        return entries.Count == 0 ? "{}" : $"{{ {string.Join(", ", entries)} }}";
    }

    public static string MaskHeaderValue(string headerName, string? rawValue)
    {
        if (string.IsNullOrEmpty(rawValue))
        {
            return string.Empty;
        }

        if (headerName.Equals("Authorization", StringComparison.OrdinalIgnoreCase) ||
            headerName.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase))
        {
            var spaceIdx = rawValue.IndexOf(' ');
            if (spaceIdx > 0)
            {
                var scheme = rawValue[..spaceIdx];
                var credential = rawValue[(spaceIdx + 1)..].Trim();
                return $"{scheme} {MaskToken(credential)}";
            }

            return MaskToken(rawValue);
        }

        if (headerName.Equals("Cookie", StringComparison.OrdinalIgnoreCase))
        {
            var pairs = rawValue.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            return string.Join("; ", pairs.Select(MaskCookiePair));
        }

        if (headerName.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase))
        {
            var segments = rawValue.Split(';', StringSplitOptions.TrimEntries);
            if (segments.Length > 0)
            {
                segments[0] = MaskCookiePair(segments[0]);
            }

            return string.Join("; ", segments);
        }

        var normalized = NormalizeKey(headerName);
        if (normalized.Contains("token", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("apikey", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("authorization", StringComparison.OrdinalIgnoreCase))
        {
            return MaskToken(rawValue);
        }

        return JwtPattern.Replace(rawValue, m => MaskToken(m.Value));
    }

    public static string MaskBody(string? body, bool isRequest, int maxLength = 16_384)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return string.Empty;
        }

        string masked;
        if (TryMaskJson(body, isRequest, out var maskedJson))
        {
            masked = maskedJson;
        }
        else
        {
            masked = MaskPlainTextFallback(body);
        }

        if (maxLength > 0 && masked.Length > maxLength)
        {
            return $"{masked[..maxLength]}... [truncated, total {masked.Length} chars]";
        }

        return masked;
    }

    private static bool TryMaskJson(string rawJson, bool isRequest, out string maskedJson)
    {
        maskedJson = string.Empty;
        var trimmed = rawJson.AsSpan().TrimStart();
        if (trimmed.IsEmpty || (trimmed[0] != '{' && trimmed[0] != '['))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
            {
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                Indented = false
            }))
            {
                WriteMaskedElement(writer, doc.RootElement, propertyName: null, isRequest);
            }

            maskedJson = Encoding.UTF8.GetString(stream.ToArray());
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static void WriteMaskedElement(Utf8JsonWriter writer, JsonElement element, string? propertyName, bool isRequest)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var prop in element.EnumerateObject())
                {
                    writer.WritePropertyName(prop.Name);
                    WriteMaskedElement(writer, prop.Value, prop.Name, isRequest);
                }
                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteMaskedElement(writer, item, propertyName: null, isRequest);
                }
                writer.WriteEndArray();
                break;

            case JsonValueKind.String:
                var strVal = element.GetString() ?? string.Empty;
                writer.WriteStringValue(MaskJsonStringValue(propertyName, strVal, isRequest));
                break;

            case JsonValueKind.Number:
                if (propertyName != null && ShouldFullMaskProperty(propertyName, isRequest))
                {
                    writer.WriteStringValue(FullMask);
                }
                else
                {
                    writer.WriteRawValue(element.GetRawText(), skipInputValidation: true);
                }
                break;

            default:
                writer.WriteRawValue(element.GetRawText(), skipInputValidation: true);
                break;
        }
    }

    private static string MaskJsonStringValue(string? propertyName, string value, bool isRequest)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (!string.IsNullOrEmpty(propertyName))
        {
            var normalized = NormalizeKey(propertyName);
            if (TokenJsonKeys.Contains(normalized))
            {
                return MaskToken(value);
            }

            if (ShouldFullMaskProperty(normalized, isRequest))
            {
                return MaskSecret(value);
            }
        }

        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("rtsps://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase))
        {
            return MaskUriString(value);
        }

        if (JwtPattern.IsMatch(value))
        {
            return JwtPattern.Replace(value, m => MaskToken(m.Value));
        }

        return value;
    }

    private static bool ShouldFullMaskProperty(string propertyOrNormalizedName, bool isRequest)
    {
        var normalized = NormalizeKey(propertyOrNormalizedName);
        if (FullSecretJsonKeys.Contains(normalized))
        {
            return true;
        }

        // In login/verification requests, "code" is the user's SMS/email OTP;
        // in responses, "code" is Bambu Cloud's numeric/string API status code.
        if (isRequest && normalized.Equals("code", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static string MaskPlainTextFallback(string text)
    {
        var result = FallbackJsonSecretPattern.Replace(text, match =>
        {
            var key = match.Groups[1].Value;
            var val = match.Groups[2].Value;
            if (string.IsNullOrEmpty(val))
            {
                return match.Value;
            }

            var normalized = NormalizeKey(key);
            var maskedVal = TokenJsonKeys.Contains(normalized) ? MaskToken(val) : FullMask;
            return $"\"{key}\":\"{maskedVal}\"";
        });

        result = BearerPattern.Replace(result, match =>
            $"{match.Groups[1].Value} {MaskToken(match.Groups[2].Value)}");

        result = JwtPattern.Replace(result, match => MaskToken(match.Value));
        return result;
    }

    private static void AppendMaskedHeaders(HttpHeaders? headers, List<string> target)
    {
        if (headers == null)
        {
            return;
        }

        foreach (var header in headers)
        {
            var joined = string.Join(", ", header.Value);
            target.Add($"{header.Key}: {MaskHeaderValue(header.Key, joined)}");
        }
    }

    private static string MaskCookiePair(string pair)
    {
        var eqIdx = pair.IndexOf('=');
        if (eqIdx <= 0)
        {
            return FullMask;
        }

        var name = pair[..eqIdx].Trim();
        var val = pair[(eqIdx + 1)..];
        return string.IsNullOrEmpty(val) ? $"{name}=" : $"{name}={FullMask}";
    }

    private static string NormalizeKey(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return string.Empty;
        }

        Span<char> buffer = stackalloc char[key.Length];
        var idx = 0;
        foreach (var ch in key)
        {
            if (ch != '_' && ch != '-')
            {
                buffer[idx++] = char.ToLowerInvariant(ch);
            }
        }

        return new string(buffer[..idx]);
    }
}
