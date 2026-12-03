using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Runtime;

public class BambuCloudHttpLoggingHandler : DelegatingHandler, ITransientDependency
{
    private readonly ILogger<BambuCloudHttpLoggingHandler> _logger;
    private readonly IOptions<BambuLabPrinterOptions> _options;

    public BambuCloudHttpLoggingHandler(
        ILogger<BambuCloudHttpLoggingHandler> logger,
        IOptions<BambuLabPrinterOptions> options)
    {
        _logger = logger;
        _options = options;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var opts = _options.Value;
        if (!opts.EnableHttpLogging)
        {
            return await base.SendAsync(request, cancellationToken);
        }

        var maxBodyLength = opts.MaxHttpLogBodyLength;
        var method = request.Method.Method;
        var maskedUri = BambuSensitiveDataMasker.MaskUri(request.RequestUri);
        var requestHeaders = BambuSensitiveDataMasker.FormatHeaders(request.Headers, request.Content?.Headers);
        var requestBody = await ReadAndMaskContentAsync(request.Content, isRequest: true, maxBodyLength, cancellationToken);

        _logger.LogInformation(
            "[BambuCloud HTTP >>] {Method} {Uri} | Headers: {Headers} | Body: {Body}",
            method,
            maskedUri,
            requestHeaders,
            string.IsNullOrEmpty(requestBody) ? "(none)" : requestBody);

        var startTimestamp = Stopwatch.GetTimestamp();
        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            var failedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
            _logger.LogError(
                ex,
                "[BambuCloud HTTP !!] {Method} {Uri} failed after {ElapsedMs:F1}ms",
                method,
                maskedUri,
                failedMs);
            throw;
        }

        var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
        var responseHeaders = BambuSensitiveDataMasker.FormatHeaders(response.Headers, response.Content?.Headers);
        var responseBody = await ReadAndMaskContentAsync(response.Content, isRequest: false, maxBodyLength, cancellationToken);
        var statusCode = (int)response.StatusCode;

        if (response.IsSuccessStatusCode)
        {
            _logger.LogInformation(
                "[BambuCloud HTTP <<] {StatusCode} {ReasonPhrase} ({ElapsedMs:F1}ms) {Method} {Uri} | Headers: {Headers} | Body: {Body}",
                statusCode,
                response.ReasonPhrase ?? string.Empty,
                elapsedMs,
                method,
                maskedUri,
                responseHeaders,
                string.IsNullOrEmpty(responseBody) ? "(empty)" : responseBody);
        }
        else
        {
            _logger.LogWarning(
                "[BambuCloud HTTP <<] {StatusCode} {ReasonPhrase} ({ElapsedMs:F1}ms) {Method} {Uri} | Headers: {Headers} | Body: {Body}",
                statusCode,
                response.ReasonPhrase ?? string.Empty,
                elapsedMs,
                method,
                maskedUri,
                responseHeaders,
                string.IsNullOrEmpty(responseBody) ? "(empty)" : responseBody);
        }

        return response;
    }

    private static async Task<string> ReadAndMaskContentAsync(
        HttpContent? content,
        bool isRequest,
        int maxBodyLength,
        CancellationToken cancellationToken)
    {
        if (content == null)
        {
            return string.Empty;
        }

        var mediaType = content.Headers.ContentType?.MediaType;
        if (!IsLoggableTextMediaType(mediaType))
        {
            return $"(binary {mediaType}, {content.Headers.ContentLength?.ToString() ?? "unknown"} bytes)";
        }

        await content.LoadIntoBufferAsync();
        var raw = await content.ReadAsStringAsync(cancellationToken);
        return BambuSensitiveDataMasker.MaskBody(raw, isRequest, maxBodyLength);
    }

    private static bool IsLoggableTextMediaType(string? mediaType)
    {
        if (string.IsNullOrWhiteSpace(mediaType))
        {
            return true;
        }

        return mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase) ||
               mediaType.Contains("json", StringComparison.OrdinalIgnoreCase) ||
               mediaType.Contains("xml", StringComparison.OrdinalIgnoreCase) ||
               mediaType.Contains("x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase);
    }
}
