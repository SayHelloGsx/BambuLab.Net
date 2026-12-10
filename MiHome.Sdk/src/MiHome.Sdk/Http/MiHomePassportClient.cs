using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiHome.Sdk.Crypto;

namespace MiHome.Sdk.Http;

public interface IMiHomePassportClient
{
    Task<MiHomeQrLoginTicket> StartQrLoginAsync(CancellationToken cancellationToken = default);

    Task<MiHomeQrPollResult> PollQrLoginAsync(
        MiHomeQrLoginTicket ticket,
        TimeSpan? pollWaitTimeout = null,
        CancellationToken cancellationToken = default);

    Task<MiHomeSession> RefreshSessionAsync(
        string xiaomiUserId,
        string passToken,
        string? deviceId = null,
        CancellationToken cancellationToken = default);
}

public class MiHomePassportClient : IMiHomePassportClient
{
    public const string DefaultPassportBaseUrl = "https://account.xiaomi.com";
    public const string DefaultMiHomeUserAgent =
        "APP/com.xiaomi.mihome APPV/6.0.103 iosPassportSDK/3.9.0 iOS/14.4 miHSTS";
    private const string XiaomiJsonPrefix = "&&&START&&&";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private readonly Func<HttpMessageHandler>? _handlerFactory;

    public MiHomePassportClient(Func<HttpMessageHandler>? handlerFactory = null)
    {
        _handlerFactory = handlerFactory;
    }

    public virtual async Task<MiHomeQrLoginTicket> StartQrLoginAsync(CancellationToken cancellationToken = default)
    {
        var deviceId = MiHomeCrypto.GenerateDeviceId();
        using var sessionHttp = CreateSessionHttp(deviceId);

        var serviceLoginUrl = $"{DefaultPassportBaseUrl}/pass/serviceLogin?sid=xiaomiio&_json=true";
        using var step1Req = CreateRequest(HttpMethod.Get, serviceLoginUrl);
        using var step1Resp = await sessionHttp.Client.SendAsync(step1Req, cancellationToken);
        step1Resp.EnsureSuccessStatusCode();

        var step1Body = StripXiaomiPrefix(await step1Resp.Content.ReadAsStringAsync(cancellationToken));
        var step1 = JsonSerializer.Deserialize<ServiceLoginResponse>(step1Body, JsonOptions)
            ?? throw new MiHomeCloudException("Failed to parse Xiaomi serviceLogin response.");

        var serviceParam = ExtractQueryParameter(step1.Location, "serviceParam") ?? string.Empty;
        var dc = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

        var queryParams = new Dictionary<string, string?>
        {
            ["_qrsize"] = "240",
            ["qs"] = step1.Qs ?? string.Empty,
            ["bizDeviceType"] = string.Empty,
            ["callback"] = step1.Callback ?? string.Empty,
            ["_json"] = "true",
            ["theme"] = string.Empty,
            ["sid"] = string.IsNullOrWhiteSpace(step1.Sid) ? "xiaomiio" : step1.Sid,
            ["needTheme"] = "false",
            ["showActiveX"] = "false",
            ["serviceParam"] = serviceParam,
            ["_local"] = "zh_CN",
            ["_sign"] = step1.Sign ?? string.Empty,
            ["_dc"] = dc
        };

        var loginUrlEndpoint = $"{DefaultPassportBaseUrl}/longPolling/loginUrl?{BuildQueryString(queryParams)}";
        using var step2Req = CreateRequest(HttpMethod.Get, loginUrlEndpoint);
        using var step2Resp = await sessionHttp.Client.SendAsync(step2Req, cancellationToken);
        step2Resp.EnsureSuccessStatusCode();

        var step2Body = StripXiaomiPrefix(await step2Resp.Content.ReadAsStringAsync(cancellationToken));
        var step2 = JsonSerializer.Deserialize<QrLoginUrlResponse>(step2Body, JsonOptions)
            ?? throw new MiHomeCloudException("Failed to parse Xiaomi QR loginUrl response.");

        if (step2.Code != 0 || string.IsNullOrWhiteSpace(step2.Lp))
        {
            throw new MiHomeCloudException(
                $"Xiaomi QR loginUrl failed (code={step2.Code}): {step2.Desc ?? step2.Description ?? "unknown"}",
                miHomeCode: step2.Code);
        }

        var timeoutSeconds = step2.Timeout > 0 ? step2.Timeout : 180;
        var loginUrl = step2.LoginUrl ?? string.Empty;
        var qrImageUrl = !string.IsNullOrWhiteSpace(step2.Qr) ? step2.Qr! : loginUrl;

        return new MiHomeQrLoginTicket
        {
            QrImageUrl = qrImageUrl,
            LoginUrl = loginUrl,
            LongPollUrl = step2.Lp!,
            DeviceId = deviceId,
            TimeoutSeconds = timeoutSeconds,
            ExpiresAtUtc = DateTime.UtcNow.AddSeconds(timeoutSeconds)
        };
    }

    public virtual async Task<MiHomeQrPollResult> PollQrLoginAsync(
        MiHomeQrLoginTicket ticket,
        TimeSpan? pollWaitTimeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        if (DateTime.UtcNow >= ticket.ExpiresAtUtc)
        {
            return new MiHomeQrPollResult(MiHomeQrPollStatus.Expired, ErrorMessage: "QR code has expired.");
        }

        var waitDuration = pollWaitTimeout ?? TimeSpan.FromSeconds(10);
        using var sessionHttp = CreateSessionHttp(ticket.DeviceId);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(waitDuration);

        string pollRawBody;
        try
        {
            using var pollReq = CreateRequest(HttpMethod.Get, ticket.LongPollUrl);
            pollReq.Headers.ConnectionClose = false;
            using var pollResp = await sessionHttp.Client.SendAsync(
                pollReq,
                HttpCompletionOption.ResponseContentRead,
                timeoutCts.Token);
            pollResp.EnsureSuccessStatusCode();
            pollRawBody = await pollResp.Content.ReadAsStringAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            if (DateTime.UtcNow >= ticket.ExpiresAtUtc)
            {
                return new MiHomeQrPollResult(MiHomeQrPollStatus.Expired, ErrorMessage: "QR code has expired.");
            }

            return new MiHomeQrPollResult(MiHomeQrPollStatus.Pending);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout)
        {
            return new MiHomeQrPollResult(MiHomeQrPollStatus.Pending);
        }

        var pollJson = StripXiaomiPrefix(pollRawBody);
        if (string.IsNullOrWhiteSpace(pollJson))
        {
            return new MiHomeQrPollResult(MiHomeQrPollStatus.Pending);
        }

        var pollResult = JsonSerializer.Deserialize<QrPollCompleteResponse>(pollJson, JsonOptions);
        if (pollResult == null)
        {
            return new MiHomeQrPollResult(MiHomeQrPollStatus.Failed, ErrorMessage: "Invalid Xiaomi QR poll payload.");
        }

        if (pollResult.Code != 0)
        {
            // Timeout / waiting codes from Xiaomi long-polling server
            if (pollResult.Code is 70016 or 70008)
            {
                return new MiHomeQrPollResult(
                    MiHomeQrPollStatus.Expired,
                    ErrorMessage: pollResult.Desc ?? pollResult.Description ?? "QR code expired.");
            }

            return new MiHomeQrPollResult(
                MiHomeQrPollStatus.Failed,
                ErrorMessage: pollResult.Desc ?? pollResult.Description ?? $"Xiaomi login rejected (code={pollResult.Code}).");
        }

        if (string.IsNullOrWhiteSpace(pollResult.Location) ||
            string.IsNullOrWhiteSpace(pollResult.Ssecurity) ||
            string.IsNullOrWhiteSpace(pollResult.UserId))
        {
            return new MiHomeQrPollResult(
                MiHomeQrPollStatus.Failed,
                ErrorMessage: "Xiaomi login response did not include location, ssecurity, or userId.");
        }

        var (serviceToken, expiresAtUtc) = await ExchangeLocationForServiceTokenAsync(
            sessionHttp,
            pollResult.Location!,
            pollResult.Nonce,
            pollResult.Ssecurity!,
            cancellationToken);

        var session = new MiHomeSession
        {
            XiaomiUserId = pollResult.UserId!,
            CUserId = pollResult.CUserId,
            ServiceToken = serviceToken,
            Ssecurity = pollResult.Ssecurity!,
            PassToken = pollResult.PassToken,
            DeviceId = ticket.DeviceId,
            ExpiresAtUtc = expiresAtUtc
        };

        return new MiHomeQrPollResult(MiHomeQrPollStatus.Succeeded, session);
    }

    public virtual async Task<MiHomeSession> RefreshSessionAsync(
        string xiaomiUserId,
        string passToken,
        string? deviceId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(xiaomiUserId);
        ArgumentException.ThrowIfNullOrWhiteSpace(passToken);

        var effectiveDeviceId = string.IsNullOrWhiteSpace(deviceId)
            ? MiHomeCrypto.GenerateDeviceId()
            : deviceId!;

        using var sessionHttp = CreateSessionHttp(effectiveDeviceId);
        var passportUri = new Uri(DefaultPassportBaseUrl);
        sessionHttp.Cookies.Add(passportUri, new Cookie("userId", xiaomiUserId));
        sessionHttp.Cookies.Add(passportUri, new Cookie("passToken", passToken));

        var serviceLoginUrl = $"{DefaultPassportBaseUrl}/pass/serviceLogin?sid=xiaomiio&_json=true";
        using var req = CreateRequest(HttpMethod.Get, serviceLoginUrl);
        using var resp = await sessionHttp.Client.SendAsync(req, cancellationToken);
        resp.EnsureSuccessStatusCode();

        var body = StripXiaomiPrefix(await resp.Content.ReadAsStringAsync(cancellationToken));
        var parsed = JsonSerializer.Deserialize<QrPollCompleteResponse>(body, JsonOptions)
            ?? throw new MiHomeCloudException("Failed to parse Xiaomi session refresh response.", isAuthExpired: true);

        if (parsed.Code != 0 ||
            string.IsNullOrWhiteSpace(parsed.Ssecurity) ||
            string.IsNullOrWhiteSpace(parsed.Location))
        {
            throw new MiHomeCloudException(
                $"Xiaomi passToken session refresh failed (code={parsed.Code}): {parsed.Desc ?? parsed.Description ?? "expired"}",
                miHomeCode: parsed.Code,
                isAuthExpired: true);
        }

        var (serviceToken, expiresAtUtc) = await ExchangeLocationForServiceTokenAsync(
            sessionHttp,
            parsed.Location!,
            parsed.Nonce,
            parsed.Ssecurity!,
            cancellationToken);

        return new MiHomeSession
        {
            XiaomiUserId = string.IsNullOrWhiteSpace(parsed.UserId) ? xiaomiUserId : parsed.UserId!,
            CUserId = parsed.CUserId,
            ServiceToken = serviceToken,
            Ssecurity = parsed.Ssecurity!,
            PassToken = string.IsNullOrWhiteSpace(parsed.PassToken) ? passToken : parsed.PassToken,
            DeviceId = effectiveDeviceId,
            ExpiresAtUtc = expiresAtUtc
        };
    }

    public static string StripXiaomiPrefix(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var trimmed = raw.Trim();
        if (trimmed.StartsWith(XiaomiJsonPrefix, StringComparison.Ordinal))
        {
            return trimmed[XiaomiJsonPrefix.Length..].Trim();
        }

        return trimmed;
    }

    private static async Task<(string ServiceToken, DateTime ExpiresAtUtc)> ExchangeLocationForServiceTokenAsync(
        PassportHttpSession sessionHttp,
        string locationUrl,
        long? nonce,
        string ssecurity,
        CancellationToken cancellationToken)
    {
        var targetUrl = locationUrl;
        if (nonce.HasValue && !locationUrl.Contains("clientSign=", StringComparison.OrdinalIgnoreCase))
        {
            var rawSign = $"nonce={nonce.Value}&{ssecurity}";
            var clientSign = Convert.ToBase64String(SHA1.HashData(Encoding.UTF8.GetBytes(rawSign)));
            var sep = locationUrl.Contains('?') ? "&" : "?";
            targetUrl = $"{locationUrl}{sep}clientSign={Uri.EscapeDataString(clientSign)}";
        }

        using var req = CreateRequest(HttpMethod.Get, targetUrl);
        using var resp = await sessionHttp.Client.SendAsync(req, cancellationToken);
        if (!resp.IsSuccessStatusCode && (int)resp.StatusCode is < 300 or >= 400)
        {
            throw new MiHomeCloudException(
                $"Xiaomi STS serviceToken exchange failed with HTTP {(int)resp.StatusCode}.",
                resp.StatusCode,
                isAuthExpired: true);
        }

        string? serviceToken = null;
        DateTime? expiresAtUtc = null;

        if (resp.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            foreach (var header in setCookies)
            {
                TryExtractServiceTokenFromSetCookie(header, ref serviceToken, ref expiresAtUtc);
            }
        }

        if (string.IsNullOrWhiteSpace(serviceToken) && Uri.TryCreate(targetUrl, UriKind.Absolute, out var locUri))
        {
            foreach (Cookie cookie in sessionHttp.Cookies.GetCookies(locUri))
            {
                if (string.Equals(cookie.Name, "serviceToken", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(cookie.Value))
                {
                    serviceToken = cookie.Value;
                    if (cookie.Expires > DateTime.UtcNow)
                    {
                        expiresAtUtc = cookie.Expires.ToUniversalTime();
                    }
                }
            }
        }

        // Fallback: retry raw locationUrl without appended clientSign if STS endpoint already embedded signature
        if (string.IsNullOrWhiteSpace(serviceToken) && !string.Equals(targetUrl, locationUrl, StringComparison.Ordinal))
        {
            using var fallbackReq = CreateRequest(HttpMethod.Get, locationUrl);
            using var fallbackResp = await sessionHttp.Client.SendAsync(fallbackReq, cancellationToken);
            if (fallbackResp.Headers.TryGetValues("Set-Cookie", out var fallbackCookies))
            {
                foreach (var header in fallbackCookies)
                {
                    TryExtractServiceTokenFromSetCookie(header, ref serviceToken, ref expiresAtUtc);
                }
            }
        }

        if (string.IsNullOrWhiteSpace(serviceToken))
        {
            throw new MiHomeCloudException("Xiaomi STS endpoint did not return a serviceToken cookie.", isAuthExpired: true);
        }

        return (serviceToken!, expiresAtUtc ?? DateTime.UtcNow.AddDays(27));
    }

    internal static void TryExtractServiceTokenFromSetCookie(
        string setCookieHeader,
        ref string? serviceToken,
        ref DateTime? expiresAtUtc)
    {
        if (string.IsNullOrWhiteSpace(setCookieHeader))
        {
            return;
        }

        var segments = setCookieHeader.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var foundInThisCookie = false;

        foreach (var seg in segments)
        {
            if (seg.StartsWith("serviceToken=", StringComparison.OrdinalIgnoreCase))
            {
                var val = seg["serviceToken=".Length..].Trim();
                if (!string.IsNullOrWhiteSpace(val) && !string.Equals(val, "EXPIRED", StringComparison.OrdinalIgnoreCase))
                {
                    serviceToken = val;
                    foundInThisCookie = true;
                }
            }
            else if (foundInThisCookie && seg.StartsWith("Expires=", StringComparison.OrdinalIgnoreCase))
            {
                var rawDate = seg["Expires=".Length..].Trim();
                if (DateTimeOffset.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
                {
                    expiresAtUtc = parsed.UtcDateTime;
                }
            }
        }
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string url)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.TryAddWithoutValidation("User-Agent", DefaultMiHomeUserAgent);
        req.Headers.TryAddWithoutValidation("Accept", "*/*");
        return req;
    }

    private PassportHttpSession CreateSessionHttp(string deviceId)
    {
        var cookies = new CookieContainer();
        var passportUri = new Uri(DefaultPassportBaseUrl);
        cookies.Add(passportUri, new Cookie("sdkVersion", "3.9"));
        cookies.Add(passportUri, new Cookie("deviceId", deviceId));

        HttpMessageHandler handler;
        if (_handlerFactory != null)
        {
            handler = _handlerFactory();
        }
        else
        {
            handler = new SocketsHttpHandler
            {
                CookieContainer = cookies,
                UseCookies = true,
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.All
            };
        }

        var client = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = TimeSpan.FromSeconds(65)
        };

        return new PassportHttpSession(client, cookies);
    }

    private static string? ExtractQueryParameter(string? url, string key)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var query = uri.Query.TrimStart('?');
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2 && string.Equals(kv[0], key, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(kv[1]);
            }
        }

        return null;
    }

    private static string BuildQueryString(IEnumerable<KeyValuePair<string, string?>> pairs)
    {
        var sb = new StringBuilder();
        foreach (var (k, v) in pairs)
        {
            if (sb.Length > 0)
            {
                sb.Append('&');
            }

            sb.Append(Uri.EscapeDataString(k));
            sb.Append('=');
            sb.Append(Uri.EscapeDataString(v ?? string.Empty));
        }

        return sb.ToString();
    }

    private sealed class PassportHttpSession : IDisposable
    {
        public HttpClient Client { get; }
        public CookieContainer Cookies { get; }

        public PassportHttpSession(HttpClient client, CookieContainer cookies)
        {
            Client = client;
            Cookies = cookies;
        }

        public void Dispose() => Client.Dispose();
    }

    private sealed class ServiceLoginResponse
    {
        [JsonPropertyName("qs")]
        public string? Qs { get; set; }

        [JsonPropertyName("sid")]
        public string? Sid { get; set; }

        [JsonPropertyName("callback")]
        public string? Callback { get; set; }

        [JsonPropertyName("_sign")]
        public string? Sign { get; set; }

        [JsonPropertyName("location")]
        public string? Location { get; set; }
    }

    private sealed class QrLoginUrlResponse
    {
        [JsonPropertyName("code")]
        public int Code { get; set; }

        [JsonPropertyName("loginUrl")]
        public string? LoginUrl { get; set; }

        [JsonPropertyName("qr")]
        public string? Qr { get; set; }

        [JsonPropertyName("lp")]
        public string? Lp { get; set; }

        [JsonPropertyName("timeout")]
        public int Timeout { get; set; }

        [JsonPropertyName("desc")]
        public string? Desc { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }
    }

    private sealed class QrPollCompleteResponse
    {
        [JsonPropertyName("code")]
        public int Code { get; set; }

        [JsonPropertyName("ssecurity")]
        public string? Ssecurity { get; set; }

        [JsonPropertyName("nonce")]
        public long? Nonce { get; set; }

        [JsonPropertyName("userId")]
        [JsonConverter(typeof(FlexibleStringJsonConverter))]
        public string? UserId { get; set; }

        [JsonPropertyName("cUserId")]
        public string? CUserId { get; set; }

        [JsonPropertyName("passToken")]
        public string? PassToken { get; set; }

        [JsonPropertyName("location")]
        public string? Location { get; set; }

        [JsonPropertyName("desc")]
        public string? Desc { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }
    }
}

internal sealed class FlexibleStringJsonConverter : JsonConverter<string?>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => reader.TryGetInt64(out var l)
                ? l.ToString(CultureInfo.InvariantCulture)
                : reader.GetDouble().ToString(CultureInfo.InvariantCulture),
            JsonTokenType.Null => null,
            _ => JsonDocument.ParseValue(ref reader).RootElement.ToString()
        };
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
