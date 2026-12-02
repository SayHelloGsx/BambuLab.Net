using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BambuLab.Sdk.Http;

public class AccessTokenData
{
    [JsonPropertyName("accessToken")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("refreshToken")]
    public string RefreshToken { get; set; } = string.Empty;

    [JsonPropertyName("expiresIn")]
    public int ExpiresIn { get; set; }

    [JsonPropertyName("refreshExpiresIn")]
    public int RefreshExpiresIn { get; set; }

    [JsonPropertyName("tfaKey")]
    public string TfaKey { get; set; } = string.Empty;

    [JsonPropertyName("accessMethod")]
    public string AccessMethod { get; set; } = string.Empty;

    [JsonPropertyName("loginType")]
    public string LoginType { get; set; } = string.Empty;

    /// <summary>
    /// Resolved MQTT username (e.g. "u_123456789") fetched from /v1/design-user-service/my/preference or JWT payload.
    /// </summary>
    public string MqttUserName { get; set; } = string.Empty;

    /// <summary>
    /// Explicit UTC expiration time if known when token was issued.
    /// </summary>
    public DateTimeOffset? ExpiresAtUtc { get; set; }

    public virtual DateTimeOffset GetExpireOn()
    {
        if (ExpiresAtUtc.HasValue)
        {
            return ExpiresAtUtc.Value;
        }

        if (TryGetClaimFromJwt("exp", out var expRaw) && long.TryParse(expRaw, out var expUnix))
        {
            return DateTimeOffset.FromUnixTimeSeconds(expUnix);
        }

        if (ExpiresIn > 0)
        {
            return DateTimeOffset.UtcNow.AddSeconds(ExpiresIn);
        }

        return DateTimeOffset.UtcNow.AddDays(30);
    }

    public virtual string GetUserName()
    {
        if (!string.IsNullOrWhiteSpace(MqttUserName))
        {
            return MqttUserName;
        }

        if (TryGetClaimFromJwt("username", out var jwtUser) && !string.IsNullOrWhiteSpace(jwtUser))
        {
            return jwtUser;
        }

        return string.Empty;
    }

    public virtual bool IsExpired()
    {
        if (string.IsNullOrWhiteSpace(AccessToken))
        {
            return true;
        }

        return GetExpireOn() <= DateTimeOffset.UtcNow.AddMinutes(1);
    }

    protected virtual bool TryGetClaimFromJwt(string key, out string value)
    {
        value = string.Empty;
        if (string.IsNullOrWhiteSpace(AccessToken))
        {
            return false;
        }

        var parts = AccessToken.Split('.');
        if (parts.Length < 2)
        {
            return false;
        }

        try
        {
            var b64 = parts[1].Replace('-', '+').Replace('_', '/');
            b64 += new string('=', (4 - b64.Length % 4) % 4);
            var bytes = Convert.FromBase64String(b64);
            using var doc = JsonDocument.Parse(bytes);
            if (doc.RootElement.TryGetProperty(key, out var prop) && prop.ValueKind != JsonValueKind.Null)
            {
                value = prop.ValueKind == JsonValueKind.String ? prop.GetString() ?? string.Empty : prop.ToString();
                return true;
            }
        }
        catch
        {
            // Non-JWT or opaque Bambu Cloud token; caller falls back to /my/preference.
        }

        return false;
    }
}
