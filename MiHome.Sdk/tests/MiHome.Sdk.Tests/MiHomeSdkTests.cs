using System.IO.Compression;
using System.Net;
using System.Text;
using MiHome.Sdk.Crypto;
using MiHome.Sdk.Http;
using MiHome.Sdk.Security;
using MiHome.Sdk.Spec;
using Xunit;

namespace MiHome.Sdk.Tests;

public class MiHomeSdkTests
{
    [Fact]
    public void Rc4_And_Sha1Signature_MatchReferenceGoldenVectors()
    {
        const string ssecurity = "MDEyMzQ1Njc4OWFiY2RlZg==";
        const string nonce = "AQIDBAUGBwgAAAEC";
        const string expectedSignedNonce = "Hy19lyAdPJiqZbagjvk8Ye4mJHSwedWuadbYCAz1BZA=";
        const string plainPayload = "{\"did\":\"123\",\"siid\":5,\"aiid\":1,\"in\":[\"hello\"]}";
        const string expectedCipher = "pxh1sWmSUcfp2SCs5MGr8hPtSOuC4Y062cWc2uXZE9fPmZTq7X7G4PvnCorNoQ==";

        var signedNonce = MiHomeCrypto.ComputeSignedNonce(ssecurity, nonce);
        Assert.Equal(expectedSignedNonce, signedNonce);

        var encrypted = MiHomeCrypto.EncryptRc4(signedNonce, plainPayload);
        Assert.Equal(expectedCipher, encrypted);

        var decrypted = MiHomeCrypto.DecryptRc4(signedNonce, encrypted);
        Assert.Equal(plainPayload, decrypted);

        var sha1 = MiHomeCrypto.ComputeSha1Signature(
            "POST",
            "https://api.io.mi.com/app/miotspec/action",
            new[] { new KeyValuePair<string, string>("data", "{\"did\":\"123\"}") },
            signedNonce);
        Assert.Equal("o5rciiZTycsp5qvVrG9UhryW9yg=", sha1);
    }

    [Fact]
    public void DecryptRc4_AutomaticallyDecompressesGzippedMiotResponse()
    {
        const string ssecurity = "MDEyMzQ1Njc4OWFiY2RlZg==";
        const string nonce = "AQIDBAUGBwgAAAEC";
        var signedNonce = MiHomeCrypto.ComputeSignedNonce(ssecurity, nonce);
        const string json = "{\"code\":0,\"message\":\"ok\",\"result\":{\"list\":[]}}";

        byte[] gzBytes;
        using (var ms = new MemoryStream())
        {
            using (var gz = new GZipStream(ms, CompressionMode.Compress, leaveOpen: true))
            {
                var raw = Encoding.UTF8.GetBytes(json);
                gz.Write(raw, 0, raw.Length);
            }

            gzBytes = ms.ToArray();
        }

        var cipher = new Rc4Cipher(Convert.FromBase64String(signedNonce), drop1024: true);
        var encBase64 = Convert.ToBase64String(cipher.Transform(gzBytes));

        var actual = MiHomeCrypto.DecryptRc4(signedNonce, encBase64);
        Assert.Equal(json, actual);
    }

    [Fact]
    public void ExtractPlayTextActionFromSpecJson_ResolvesXiaoAiProAndPlayEnhanced()
    {
        const string proSpec = """
        {
          "type": "urn:miot-spec-v2:device:speaker:0000A015:xiaomi-lx06:1",
          "services": [
            { "iid": 1, "type": "urn:miot-spec-v2:service:device-information:00007801:xiaomi-lx06:1" },
            {
              "iid": 5,
              "type": "urn:miot-spec-v2:service:intelligent-speaker:0000789B:xiaomi-lx06:1",
              "description": "Intelligent Speaker",
              "actions": [
                { "iid": 1, "type": "urn:miot-spec-v2:action:play-text:00002841:xiaomi-lx06:1", "description": "Play Text" },
                { "iid": 5, "type": "urn:miot-spec-v2:action:execute-text-directive:00002842:xiaomi-lx06:1", "description": "Execute Text Directive" }
              ]
            }
          ]
        }
        """;

        var resolved = MiotSpecClient.ExtractPlayTextActionFromSpecJson(
            "xiaomi.wifispeaker.lx06",
            "urn:miot-spec-v2:device:speaker:0000A015:xiaomi-lx06:1",
            proSpec);

        Assert.NotNull(resolved);
        Assert.Equal(5, resolved!.ServiceIid);
        Assert.Equal(1, resolved.ActionIid);
    }

    [Fact]
    public async Task PassportQrLogin_StartAndPoll_ExtractsSessionAndServiceToken()
    {
        var handler = new StubHttpMessageHandler(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("/pass/serviceLogin", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "&&&START&&&{\"qs\":\"%3Fsid%3Dxiaomiio\",\"sid\":\"xiaomiio\",\"callback\":\"https://sts.api.io.mi.com/sts\",\"_sign\":\"sig123\",\"location\":\"https://account.xiaomi.com/fe/service/login?serviceParam=sp123\"}")
                };
            }

            if (url.Contains("/longPolling/loginUrl", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "&&&START&&&{\"code\":0,\"qr\":\"https://account.xiaomi.com/longPolling/qr?k=1\",\"loginUrl\":\"https://account.xiaomi.com/longPolling/login?k=1\",\"lp\":\"https://c3.lp.account.xiaomi.com/lp/1\",\"timeout\":120}")
                };
            }

            if (url.Contains("c3.lp.account.xiaomi.com/lp/1", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        "&&&START&&&{\"code\":0,\"userId\":12345678,\"cUserId\":\"c_abc\",\"ssecurity\":\"MDEyMzQ1Njc4OWFiY2RlZg==\",\"passToken\":\"pt_secret\",\"nonce\":998877,\"location\":\"https://sts.api.io.mi.com/sts?d=1\"}")
                };
            }

            if (url.Contains("sts.api.io.mi.com/sts", StringComparison.Ordinal))
            {
                var resp = new HttpResponseMessage(HttpStatusCode.Found);
                resp.Headers.TryAddWithoutValidation(
                    "Set-Cookie",
                    "serviceToken=st_secret_value; Path=/; Domain=.io.mi.com; Expires=Fri, 31 Dec 2027 23:59:59 GMT");
                return resp;
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var client = new MiHomePassportClient(() => handler);
        var ticket = await client.StartQrLoginAsync();
        Assert.Equal("https://account.xiaomi.com/longPolling/qr?k=1", ticket.QrImageUrl);

        var poll = await client.PollQrLoginAsync(ticket, TimeSpan.FromSeconds(3));
        Assert.Equal(MiHomeQrPollStatus.Succeeded, poll.Status);
        Assert.NotNull(poll.Session);
        Assert.Equal("12345678", poll.Session!.XiaomiUserId);
        Assert.Equal("st_secret_value", poll.Session.ServiceToken);
        Assert.Equal("pt_secret", poll.Session.PassToken);
    }

    [Fact]
    public void SensitiveDataMasker_RedactsTokensAndSsecurity()
    {
        const string sample = """{"serviceToken":"abc123","ssecurity":"xyz987","userId":"10001"} Cookie: serviceToken=abc123; userId=10001""";
        var masked = MiHomeSensitiveDataMasker.Mask(sample);

        Assert.DoesNotContain("abc123", masked);
        Assert.DoesNotContain("xyz987", masked);
        Assert.Contains("10001", masked);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }
}
