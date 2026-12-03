using System.Net;
using System.Text;
using BambuLab.Sdk.Http;
using Xunit;

namespace BambuLab.Sdk.Tests;

public class CloudClientTests
{
    [Fact]
    public async Task LoginWithPassword_VerifyCodeFlow_RequestsEmailCodeAndCompletesLogin()
    {
        var emailCodeSent = false;
        var handler = new StubHttpMessageHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            Assert.True(req.Headers.Contains("X-BBL-Client-Name"));

            if (path.EndsWith("v1/user-service/user/login"))
            {
                var body = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                if (body.Contains("\"password\""))
                {
                    return JsonResponse("""{"accessToken":"","loginType":"verifyCode"}""");
                }

                if (body.Contains("\"code\":\"654321\""))
                {
                    return JsonResponse("""{"accessToken":"opaque-cloud-token-abc","refreshToken":"ref-123","expiresIn":7200}""");
                }
            }

            if (path.EndsWith("v1/user-service/user/sendemail/code"))
            {
                emailCodeSent = true;
                return JsonResponse("""{"message":"success"}""");
            }

            if (path.EndsWith("v1/design-user-service/my/preference"))
            {
                Assert.Equal("Bearer", req.Headers.Authorization?.Scheme);
                Assert.Equal("opaque-cloud-token-abc", req.Headers.Authorization?.Parameter);
                return JsonResponse("""{"uid":987654321,"name":"Maker"}""");
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        using var cloud = new ChinaBambuLabCloudRequester(httpClient);

        var step1 = await cloud.LoginWithPasswordAsync("user@example.com", "secret");
        Assert.Equal(BambuCloudLoginStatus.VerificationCodeRequired, step1.Status);
        Assert.True(emailCodeSent);

        var step2 = await cloud.LoginWithEmailCodeAsync("user@example.com", "654321");
        Assert.True(step2.IsSuccess);
        Assert.Equal("u_987654321", cloud.UserName);
        Assert.Equal("opaque-cloud-token-abc", cloud.AccessToken);
    }

    [Fact]
    public async Task ChinaPhoneAccount_RoutesToSmsCodeEndpoint_And_CompletesCodeLogin()
    {
        var smsSentPayload = string.Empty;
        var handler = new StubHttpMessageHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path.EndsWith("v1/user-service/user/sendsmscode"))
            {
                smsSentPayload = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                return JsonResponse("""{"message":"success"}""");
            }

            if (path.EndsWith("v1/user-service/user/login"))
            {
                return JsonResponse("""{"accessToken":"cn-sms-token","refreshToken":"cn-ref","expiresIn":7200}""");
            }

            if (path.EndsWith("v1/design-user-service/my/preference"))
            {
                return JsonResponse("""{"uid":66778899,"name":"CnPhoneMaker"}""");
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        using var cloud = new ChinaBambuLabCloudRequester(httpClient);

        var sent = await cloud.SendVerificationCodeAsync("13800138000");
        Assert.True(sent);
        Assert.Contains("\"phone\":\"13800138000\"", smsSentPayload);

        var login = await cloud.LoginWithVerificationCodeAsync("13800138000", "246810");
        Assert.True(login.IsSuccess);
        Assert.Equal("u_66778899", cloud.UserName);
    }

    [Fact]
    public async Task LoginWithTfa_And_DirectToken_ResolvesMqttUidAndDevices()
    {
        var handler = new StubHttpMessageHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            if (path.EndsWith("v1/user-service/user/login"))
            {
                return JsonResponse("""{"accessToken":"","loginType":"tfa","tfaKey":"tfa-key-999"}""");
            }

            if (path.EndsWith("api/sign-in/tfa"))
            {
                return JsonResponse("""{"token":"tfa-issued-token"}""");
            }

            if (path.EndsWith("v1/design-user-service/my/preference"))
            {
                return JsonResponse("""{"uid":11223344,"name":"BambuUser"}""");
            }

            if (path.EndsWith("v1/iot-service/api/user/bind"))
            {
                return JsonResponse("""
                {
                  "message": "success",
                  "devices": [
                    {
                      "dev_id": "01P00A391800001",
                      "name": "Workshop P1S",
                      "online": true,
                      "print_status": "RUNNING",
                      "dev_model_name": "C12",
                      "dev_product_name": "P1S",
                      "dev_access_code": "87654321",
                      "nozzle_diameter": 0.4
                    }
                  ]
                }
                """);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        using var cloud = new PublicBambuLabCloudRequester(httpClient);

        var challenge = await cloud.LoginWithPasswordAsync("user@global.com", "pw");
        Assert.Equal(BambuCloudLoginStatus.TwoFactorRequired, challenge.Status);
        Assert.Equal("tfa-key-999", challenge.TfaKey);

        var completed = await cloud.LoginWithTfaCodeAsync(challenge.TfaKey!, "123456");
        Assert.True(completed.IsSuccess);
        Assert.Equal("u_11223344", cloud.UserName);

        var devices = await cloud.GetBoundDevicesAsync();
        Assert.Single(devices);
        Assert.Equal("01P00A391800001", devices[0].DevId);
        Assert.Equal("87654321", devices[0].DevAccessCode);
    }

    [Fact]
    public void BambuSensitiveDataMasker_RedactsTokensPasswordsCodesAndAccessCodes_WhilePreservingDiagnostics()
    {
        using var req = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.bambulab.cn/v1/user-service/my/task?deviceId=01P00A&X-Amz-Signature=super-secret-sig&token=raw-query-tok");
        req.Headers.TryAddWithoutValidation("Authorization", "Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJ1c2VybmFtZSI6InVfMTIzNDUifQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c");
        req.Headers.TryAddWithoutValidation("Cookie", "session_id=my-cookie-secret; theme=dark");
        req.Headers.TryAddWithoutValidation("X-BBL-Client-Name", "OrcaSlicer");

        var maskedUri = BambuSensitiveDataMasker.MaskUri(req.RequestUri);
        Assert.DoesNotContain("super-secret-sig", maskedUri);
        Assert.DoesNotContain("raw-query-tok", maskedUri);
        Assert.Contains("deviceId=01P00A", maskedUri);

        var maskedHeaders = BambuSensitiveDataMasker.FormatHeaders(req.Headers);
        Assert.DoesNotContain("SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c", maskedHeaders);
        Assert.DoesNotContain("my-cookie-secret", maskedHeaders);
        Assert.Contains("Bearer eyJh****sw5c", maskedHeaders);
        Assert.Contains("session_id=******", maskedHeaders);
        Assert.Contains("X-BBL-Client-Name: OrcaSlicer", maskedHeaders);

        // Request body: password, OTP "code", refreshToken, tfaCode are masked
        var rawLoginReq = """{"account":"13800138000","password":"MyRawPassword!2026","code":"884422","tfaKey":"short-tfa","tfaCode":"654321"}""";
        var maskedReq = BambuSensitiveDataMasker.MaskBody(rawLoginReq, isRequest: true);
        Assert.DoesNotContain("MyRawPassword!2026", maskedReq);
        Assert.DoesNotContain("884422", maskedReq);
        Assert.DoesNotContain("short-tfa", maskedReq);
        Assert.DoesNotContain("654321", maskedReq);
        Assert.Contains("\"account\":\"13800138000\"", maskedReq);

        // Response body: accessToken/refreshToken/dev_access_code/signed cover URL masked, while API status "code" and empty "" token stay visible
        var rawResp = """
        {
          "code": -1,
          "message": "failed",
          "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJleHAiOjE5OTk5OTk5OTl9.signature9876",
          "refreshToken": "refresh-secret-value-123456",
          "devices": [
            {
              "dev_id": "00M09A35018888",
              "dev_access_code": "13572468",
              "cover": "https://oss.bambulab.cn/cover.png?Signature=oss-secret-sig&limit=1"
            }
          ]
        }
        """;
        var maskedResp = BambuSensitiveDataMasker.MaskBody(rawResp, isRequest: false);
        Assert.Contains("\"code\":-1", maskedResp);
        Assert.Contains("\"dev_id\":\"00M09A35018888\"", maskedResp);
        Assert.DoesNotContain("signature9876", maskedResp);
        Assert.Contains("eyJh****9876", maskedResp);
        Assert.Contains("refr****3456", maskedResp);
        Assert.DoesNotContain("13572468", maskedResp);
        Assert.DoesNotContain("oss-secret-sig", maskedResp);

        var challengeResp = """{"accessToken":"","loginType":"verifyCode"}""";
        var maskedChallenge = BambuSensitiveDataMasker.MaskBody(challengeResp, isRequest: false);
        Assert.Contains("\"accessToken\":\"\"", maskedChallenge);
        Assert.Contains("\"loginType\":\"verifyCode\"", maskedChallenge);
    }

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
