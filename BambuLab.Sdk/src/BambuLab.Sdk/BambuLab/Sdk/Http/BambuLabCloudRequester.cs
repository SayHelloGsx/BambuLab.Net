using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Exceptions;
using BambuLab.Sdk.Json;

namespace BambuLab.Sdk.Http;

public abstract class BambuLabCloudRequester : IDisposable
{
    private const string MediaType = "application/json";
    private readonly bool _ownsHttpClient;
    private readonly IJsonSerializer _defaultJsonSerializer = new DefaultJsonSerializer();

    protected virtual HttpClient HttpClient { get; }
    protected virtual IJsonSerializer JsonSerializer => _defaultJsonSerializer;

    public virtual AccessTokenData? AccessTokenData { get; protected set; }
    public virtual string? AccessToken => AccessTokenData?.AccessToken;
    public virtual string UserName => AccessTokenData?.GetUserName() ?? string.Empty;

    protected abstract string Domain { get; }

    protected BambuLabCloudRequester(HttpClient? httpClient = null)
    {
        if (httpClient == null)
        {
            HttpClient = new HttpClient();
            _ownsHttpClient = true;
        }
        else
        {
            HttpClient = httpClient;
            _ownsHttpClient = false;
        }
    }

    public static BambuLabCloudRequester Create(BambuCloudRegion region, HttpClient? httpClient = null) =>
        region == BambuCloudRegion.China
            ? new ChinaBambuLabCloudRequester(httpClient)
            : new PublicBambuLabCloudRequester(httpClient);

    /// <summary>
    /// Initiates password login. Returns structured result indicating immediate success, email verification code required, or TOTP 2FA required.
    /// </summary>
    public virtual async Task<BambuCloudLoginResult> LoginWithPasswordAsync(
        string account,
        string password,
        bool autoRequestEmailCodeWhenRequired = true,
        CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, string>
        {
            ["account"] = account,
            ["password"] = password,
            ["apiError"] = string.Empty
        };

        using var request = CreateRequest(HttpMethod.Post, BambuLabUrls.LoginUrl, includeBearer: false);
        request.Content = new StringContent(await JsonSerializer.SerializeAsync(payload), Encoding.UTF8, MediaType);

        using var response = await HttpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode || string.IsNullOrWhiteSpace(body))
        {
            return new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: $"HTTP {(int)response.StatusCode}");
        }

        var tokenData = await JsonSerializer.DeserializeAsync<AccessTokenData>(body);
        if (tokenData == null)
        {
            return new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: "Empty login response");
        }

        if (!string.IsNullOrWhiteSpace(tokenData.AccessToken))
        {
            await FinalizeAuthenticatedSessionAsync(tokenData, cancellationToken);
            return new BambuCloudLoginResult(BambuCloudLoginStatus.Succeeded, TokenData: tokenData);
        }

        if (string.Equals(tokenData.LoginType, "verifyCode", StringComparison.OrdinalIgnoreCase))
        {
            if (autoRequestEmailCodeWhenRequired)
            {
                await SendVerificationCodeAsync(account, cancellationToken);
            }

            return new BambuCloudLoginResult(BambuCloudLoginStatus.VerificationCodeRequired);
        }

        if (string.Equals(tokenData.LoginType, "tfa", StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(tokenData.TfaKey))
        {
            return new BambuCloudLoginResult(BambuCloudLoginStatus.TwoFactorRequired, TfaKey: tokenData.TfaKey);
        }

        return new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: "Login rejected by Bambu Cloud");
    }

    /// <summary>
    /// Automatically sends an email verification code if account contains '@', or an SMS verification code for mobile phone numbers (matching pybambu).
    /// </summary>
    public virtual Task<bool> SendVerificationCodeAsync(string account, CancellationToken cancellationToken = default)
    {
        var trimmed = account.Trim();
        return trimmed.Contains('@')
            ? SendEmailVerificationCodeAsync(trimmed, cancellationToken)
            : SendSmsVerificationCodeAsync(trimmed, cancellationToken);
    }

    public virtual async Task<bool> SendEmailVerificationCodeAsync(string email, CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, string>
        {
            ["email"] = email,
            ["type"] = "codeLogin"
        };

        using var request = CreateRequest(HttpMethod.Post, BambuLabUrls.SendEmailCodeUrl, includeBearer: false);
        request.Content = new StringContent(await JsonSerializer.SerializeAsync(payload), Encoding.UTF8, MediaType);

        using var response = await HttpClient.SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public virtual async Task<bool> SendSmsVerificationCodeAsync(string phone, CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, string>
        {
            ["phone"] = phone,
            ["type"] = "codeLogin"
        };

        using var request = CreateRequest(HttpMethod.Post, BambuLabUrls.SendSmsCodeUrl, includeBearer: false);
        request.Content = new StringContent(await JsonSerializer.SerializeAsync(payload), Encoding.UTF8, MediaType);

        using var response = await HttpClient.SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode;
    }

    /// <summary>
    /// Completes passwordless SMS/email verification code login or secondary verification code login.
    /// </summary>
    public virtual Task<BambuCloudLoginResult> LoginWithVerificationCodeAsync(
        string account,
        string code,
        CancellationToken cancellationToken = default)
        => LoginWithEmailCodeAsync(account, code, cancellationToken);

    /// <summary>
    /// Completes passwordless email+code login or secondary verification code login.
    /// </summary>
    public virtual async Task<BambuCloudLoginResult> LoginWithEmailCodeAsync(
        string email,
        string code,
        CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, string>
        {
            ["account"] = email,
            ["code"] = code
        };

        using var request = CreateRequest(HttpMethod.Post, BambuLabUrls.LoginUrl, includeBearer: false);
        request.Content = new StringContent(await JsonSerializer.SerializeAsync(payload), Encoding.UTF8, MediaType);

        using var response = await HttpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: $"HTTP {(int)response.StatusCode}");
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var tokenData = await JsonSerializer.DeserializeAsync<AccessTokenData>(body);
        if (tokenData == null || string.IsNullOrWhiteSpace(tokenData.AccessToken))
        {
            return new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: "Invalid verification code");
        }

        await FinalizeAuthenticatedSessionAsync(tokenData, cancellationToken);
        return new BambuCloudLoginResult(BambuCloudLoginStatus.Succeeded, TokenData: tokenData);
    }

    /// <summary>
    /// Completes TOTP Two-Factor Authentication login using tfaKey and 6-digit TOTP code.
    /// </summary>
    public virtual async Task<BambuCloudLoginResult> LoginWithTfaCodeAsync(
        string tfaKey,
        string tfaCode,
        CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, string>
        {
            ["tfaKey"] = tfaKey,
            ["tfaCode"] = tfaCode
        };

        var tfaBaseUrl = Domain.Contains(".cn", StringComparison.OrdinalIgnoreCase)
            ? "https://bambulab.cn/"
            : "https://bambulab.com/";

        using var request = CreateRequest(HttpMethod.Post, new Uri(new Uri(tfaBaseUrl), BambuLabUrls.TfaLoginUrl), includeBearer: false);
        request.Content = new StringContent(await JsonSerializer.SerializeAsync(payload), Encoding.UTF8, MediaType);

        using var response = await HttpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: $"TFA HTTP {(int)response.StatusCode}");
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        string? extractedToken = null;

        using (var doc = JsonDocument.Parse(body))
        {
            if (doc.RootElement.TryGetProperty("token", out var tokenProp))
            {
                extractedToken = tokenProp.GetString();
            }
            else if (doc.RootElement.TryGetProperty("accessToken", out var accessProp))
            {
                extractedToken = accessProp.GetString();
            }
        }

        if (string.IsNullOrWhiteSpace(extractedToken))
        {
            return new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: "TFA response did not include an access token");
        }

        return await LoginWithTokenAsync(extractedToken!, null, cancellationToken);
    }

    /// <summary>
    /// Authenticates directly with an existing Bambu Cloud AccessToken (useful for OAuth / WeChat / Google / Apple accounts).
    /// Validates the token and resolves MQTT username ("u_{uid}") via /my/preference.
    /// </summary>
    public virtual async Task<BambuCloudLoginResult> LoginWithTokenAsync(
        string accessToken,
        string? refreshToken = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: "AccessToken cannot be empty");
        }

        var tokenData = new AccessTokenData
        {
            AccessToken = accessToken.Trim(),
            RefreshToken = refreshToken?.Trim() ?? string.Empty
        };

        AccessTokenData = tokenData;
        var preference = await TryGetUserPreferenceAsync(cancellationToken);
        if (preference == null || preference.Uid <= 0)
        {
            // If JWT already carries username and isn't expired, allow offline/JWT fallback; otherwise fail
            if (string.IsNullOrWhiteSpace(tokenData.GetUserName()) || tokenData.IsExpired())
            {
                AccessTokenData = null;
                return new BambuCloudLoginResult(BambuCloudLoginStatus.Failed, ErrorMessage: "AccessToken validation failed");
            }
        }
        else
        {
            tokenData.MqttUserName = preference.GetMqttUserName();
        }

        return new BambuCloudLoginResult(BambuCloudLoginStatus.Succeeded, TokenData: tokenData);
    }

    public virtual async Task<AccessTokenData?> RefreshTokenAsync(string? refreshToken = null, CancellationToken cancellationToken = default)
    {
        var tokenToUse = refreshToken ?? AccessTokenData?.RefreshToken;
        if (string.IsNullOrWhiteSpace(tokenToUse))
        {
            return null;
        }

        var payload = new Dictionary<string, string>
        {
            ["refreshToken"] = tokenToUse!
        };

        using var request = CreateRequest(HttpMethod.Post, BambuLabUrls.RefreshTokenUrl, includeBearer: false);
        request.Content = new StringContent(await JsonSerializer.SerializeAsync(payload), Encoding.UTF8, MediaType);

        using var response = await HttpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var refreshed = await JsonSerializer.DeserializeAsync<AccessTokenData>(body);
        if (refreshed == null || string.IsNullOrWhiteSpace(refreshed.AccessToken))
        {
            return null;
        }

        await FinalizeAuthenticatedSessionAsync(refreshed, cancellationToken);
        return refreshed;
    }

    public virtual async Task LoginAsync(string account, string password)
    {
        var result = await LoginWithPasswordAsync(account, password, autoRequestEmailCodeWhenRequired: false);
        if (result.Status == BambuCloudLoginStatus.VerificationCodeRequired)
        {
            throw new BambuLabHttpException(ErrorCodes.Http.VerificationCodeRequired, "Email verification code is required to complete Bambu Cloud login.");
        }

        if (result.Status == BambuCloudLoginStatus.TwoFactorRequired)
        {
            throw (BambuLabHttpException)new BambuLabHttpException(ErrorCodes.Http.TwoFactorRequired, "Two-factor authentication code is required.")
                .WithData("TfaKey", result.TfaKey);
        }

        if (!result.IsSuccess)
        {
            throw new BambuLabHttpException(ErrorCodes.Http.LoginFailed, result.ErrorMessage ?? "Login failed.");
        }
    }

    public virtual async Task<bool> TryLoginAsync(AccessTokenData accessTokenData)
    {
        if (accessTokenData == null || string.IsNullOrWhiteSpace(accessTokenData.AccessToken))
        {
            return false;
        }

        AccessTokenData = accessTokenData;
        if (AccessTokenData.IsExpired() && !string.IsNullOrWhiteSpace(AccessTokenData.RefreshToken))
        {
            var refreshed = await RefreshTokenAsync(AccessTokenData.RefreshToken);
            if (refreshed == null)
            {
                return false;
            }
        }

        if (AccessTokenData.IsExpired())
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(AccessTokenData.GetUserName()))
        {
            var pref = await TryGetUserPreferenceAsync();
            if (pref != null && pref.Uid > 0)
            {
                AccessTokenData.MqttUserName = pref.GetMqttUserName();
            }
        }

        return await IsLoggedInAsync();
    }

    public virtual async Task<bool> TryLoginAsync(string account, string password)
    {
        var result = await LoginWithPasswordAsync(account, password, autoRequestEmailCodeWhenRequired: false);
        return result.IsSuccess;
    }

    public virtual Task<bool> IsLoggedInAsync()
    {
        return Task.FromResult(AccessTokenData != null && !AccessTokenData.IsExpired());
    }

    public virtual async Task<CloudUserPreference> GetUserPreferenceAsync(CancellationToken cancellationToken = default)
    {
        var pref = await TryGetUserPreferenceAsync(cancellationToken);
        if (pref == null)
        {
            throw new BambuLabHttpException(ErrorCodes.Http.HttpRequestFailed, "Failed to retrieve Bambu Cloud user preference.");
        }

        return pref;
    }

    public virtual async Task<IReadOnlyList<CloudDeviceInfo>> GetBoundDevicesAsync(CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, BambuLabUrls.DeviceListUrl, includeBearer: true);
        using var response = await HttpClient.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw (BambuLabHttpException)new BambuLabHttpException(ErrorCodes.Http.HttpRequestFailed)
                .WithData("StatusCode", response.StatusCode.ToString());
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        if (root.TryGetProperty("message", out var msgProp) &&
            !string.Equals(msgProp.GetString(), "success", StringComparison.OrdinalIgnoreCase))
        {
            throw (BambuLabHttpException)new BambuLabHttpException(ErrorCodes.Http.ApiRequestFailed)
                .WithData("message", msgProp.GetString())
                .WithData("code", root.TryGetProperty("code", out var c) ? c.ToString() : string.Empty)
                .WithData("error", root.TryGetProperty("error", out var e) ? e.ToString() : string.Empty);
        }

        if (!root.TryGetProperty("devices", out var devicesProp) || devicesProp.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<CloudDeviceInfo>();
        }

        var list = System.Text.Json.JsonSerializer.Deserialize<List<CloudDeviceInfo>>(devicesProp.GetRawText());
        return (IReadOnlyList<CloudDeviceInfo>?)list ?? Array.Empty<CloudDeviceInfo>();
    }

    public virtual async Task<IReadOnlyList<CloudPrintTaskInfo>> GetPrintTasksAsync(
        string? deviceId = null,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var query = string.IsNullOrWhiteSpace(deviceId)
            ? $"{BambuLabUrls.TasksUrl}?limit={limit}"
            : $"{BambuLabUrls.TasksUrl}?deviceId={Uri.EscapeDataString(deviceId)}&limit={limit}";

        using var request = CreateRequest(HttpMethod.Get, query, includeBearer: true);
        using var response = await HttpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw (BambuLabHttpException)new BambuLabHttpException(ErrorCodes.Http.HttpRequestFailed)
                .WithData("StatusCode", response.StatusCode.ToString());
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("hits", out var hitsProp) || hitsProp.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<CloudPrintTaskInfo>();
        }

        var list = System.Text.Json.JsonSerializer.Deserialize<List<CloudPrintTaskInfo>>(hitsProp.GetRawText());
        return (IReadOnlyList<CloudPrintTaskInfo>?)list ?? Array.Empty<CloudPrintTaskInfo>();
    }

    public virtual async Task<JsonDocument> GetSlicerSettingsAsync(string version = "01.09.05.51", CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, $"{BambuLabUrls.SlicerSettingsUrl}?version={Uri.EscapeDataString(version)}", includeBearer: true);
        using var response = await HttpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw (BambuLabHttpException)new BambuLabHttpException(ErrorCodes.Http.HttpRequestFailed)
                .WithData("StatusCode", response.StatusCode.ToString());
        }

        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    protected virtual async Task FinalizeAuthenticatedSessionAsync(AccessTokenData tokenData, CancellationToken cancellationToken)
    {
        if (tokenData.ExpiresIn > 0 && !tokenData.ExpiresAtUtc.HasValue)
        {
            tokenData.ExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(tokenData.ExpiresIn);
        }

        AccessTokenData = tokenData;
        if (string.IsNullOrWhiteSpace(tokenData.MqttUserName))
        {
            var pref = await TryGetUserPreferenceAsync(cancellationToken);
            if (pref != null && pref.Uid > 0)
            {
                tokenData.MqttUserName = pref.GetMqttUserName();
            }
        }
    }

    protected virtual async Task<CloudUserPreference?> TryGetUserPreferenceAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = CreateRequest(HttpMethod.Get, BambuLabUrls.UserPreferenceUrl, includeBearer: true);
            using var response = await HttpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return System.Text.Json.JsonSerializer.Deserialize<CloudUserPreference>(body);
        }
        catch
        {
            return null;
        }
    }

    protected virtual HttpRequestMessage CreateRequest(HttpMethod method, string relativeUrl, bool includeBearer)
    {
        var uri = new Uri(new Uri(Domain), relativeUrl);
        return CreateRequest(method, uri, includeBearer);
    }

    protected virtual HttpRequestMessage CreateRequest(HttpMethod method, Uri absoluteUri, bool includeBearer)
    {
        var request = new HttpRequestMessage(method, absoluteUri);
        request.Headers.TryAddWithoutValidation("User-Agent", "bambu_network_agent/01.09.05.01");
        request.Headers.TryAddWithoutValidation("X-BBL-Client-Name", "OrcaSlicer");
        request.Headers.TryAddWithoutValidation("X-BBL-Client-Type", "slicer");
        request.Headers.TryAddWithoutValidation("X-BBL-Client-Version", "01.09.05.51");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaType));

        if (includeBearer && !string.IsNullOrWhiteSpace(AccessTokenData?.AccessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AccessTokenData!.AccessToken);
        }

        return request;
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            HttpClient.Dispose();
        }
    }
}
