using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk;
using BambuLab.Sdk.Camera;
using BambuLab.Sdk.Ftp;
using BambuLab.Sdk.Http;
using BambuLab.Sdk.Models;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.Modularity;

namespace Gsx.BambuLabPrinter;

public class FakeBambuCloudClientFactory : IBambuCloudClientFactory
{
    private readonly CapturedBambuHttpLogSink _logSink;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IOptions<BambuLabPrinterOptions> _options;

    public FakeBambuCloudClientFactory(
        CapturedBambuHttpLogSink logSink,
        ILoggerFactory loggerFactory,
        IOptions<BambuLabPrinterOptions> options)
    {
        _logSink = logSink;
        _loggerFactory = loggerFactory;
        _options = options;
    }

    public BambuLabCloudRequester Create(BambuLabCloudTypeEnum cloudType)
    {
        var loggingHandler = new BambuCloudHttpLoggingHandler(
            new CapturingBambuHttpLogger(_logSink, _loggerFactory),
            _options)
        {
            InnerHandler = new FakeBambuCloudHttpHandler()
        };
        var client = new HttpClient(loggingHandler);
        return cloudType == BambuLabCloudTypeEnum.China
            ? new ChinaBambuLabCloudRequester(client)
            : new PublicBambuLabCloudRequester(client);
    }

    private sealed class FakeBambuCloudHttpHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);

            if (path.EndsWith("v1/user-service/user/sendemail/code"))
            {
                return Json("""{"message":"success"}""");
            }

            if (path.EndsWith("v1/user-service/user/login"))
            {
                if (body.Contains("challenge@bambulab.cn") && !body.Contains("\"code\""))
                {
                    return Json("""{"accessToken":"","loginType":"verifyCode"}""");
                }

                if (body.Contains("wrong-password"))
                {
                    return new HttpResponseMessage(HttpStatusCode.Unauthorized);
                }

                return Json("""{"accessToken":"fake-cloud-access-token","refreshToken":"fake-refresh-token","expiresIn":7200}""");
            }

            if (path.EndsWith("v1/design-user-service/my/preference"))
            {
                return Json("""{"uid":88001122,"name":"TestMaker"}""");
            }

            if (path.EndsWith("v1/iot-service/api/user/bind"))
            {
                return Json("""
                {
                  "message": "success",
                  "devices": [
                    {
                      "dev_id": "00M09A35018888",
                      "name": "Studio X1C",
                      "online": true,
                      "print_status": "IDLE",
                      "dev_model_name": "BL-P001",
                      "dev_product_name": "X1 Carbon",
                      "dev_access_code": "13572468",
                      "nozzle_diameter": 0.4
                    }
                  ]
                }
                """);
            }

            return Json("""{"hits":[]}""");
        }

        private static HttpResponseMessage Json(string content) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            };
    }
}
