using System;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;
using Gsx.Setup.Localization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Localization;
using Volo.Abp.DependencyInjection;

namespace Gsx.Setup.Web.Middleware;

public class SetupEnforcementMiddleware : IMiddleware, ITransientDependency
{
    private const string SetupPagePath = "/Setup";
    private const string SetupApiPrefix = "/api/setup/wizard";
    private const string SetupStatusApiPath = "/api/setup/wizard/status";

    private readonly ISetupWizardAppService _wizardAppService;
    private readonly IStringLocalizer<SetupResource> _localizer;

    public SetupEnforcementMiddleware(
        ISetupWizardAppService wizardAppService,
        IStringLocalizer<SetupResource> localizer)
    {
        _wizardAppService = wizardAppService;
        _localizer = localizer;
    }

    public virtual async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        if (IsStaticOrFrameworkAsset(path))
        {
            await next(context);
            return;
        }

        ApplyExplicitQueryCultureIfPresent(context);

        var status = await _wizardAppService.GetStatusAsync(context.RequestAborted);
        var isSetupPage = IsSetupPagePath(path);
        var isSetupApi = path.StartsWith(SetupApiPrefix, StringComparison.OrdinalIgnoreCase);
        var isStatusProbe = string.Equals(path, SetupStatusApiPath, StringComparison.OrdinalIgnoreCase) &&
                            HttpMethods.IsGet(context.Request.Method);

        if (status.IsInitialized)
        {
            // Status probe remains readable (redacted) so the wizard JS can detect completion after reload.
            if (isStatusProbe)
            {
                await next(context);
                return;
            }

            // Permanently lock all Web setup pages and mutation/schema APIs once initialized.
            if (isSetupPage || isSetupApi)
            {
                await WriteLockedResponseAsync(context, isSetupApi);
                return;
            }

            await next(context);
            return;
        }

        // System is NOT initialized yet: allow only /Setup and /api/setup/wizard/*.
        if (isSetupPage || isSetupApi)
        {
            await next(context);
            return;
        }

        if (IsApiRequest(context, path))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.ContentType = "application/json; charset=utf-8";
            var payload = JsonSerializer.Serialize(new
            {
                error = new
                {
                    code = "Setup:Required",
                    message = "System initialization has not been completed yet. Navigate to /Setup or run gsx-setup on the host."
                }
            });
            await context.Response.WriteAsync(payload, context.RequestAborted);
            return;
        }

        context.Response.Redirect(SetupPagePath, permanent: false);
    }

    private async Task WriteLockedResponseAsync(HttpContext context, bool isApi)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;

        if (isApi || IsApiRequest(context, context.Request.Path.Value ?? string.Empty))
        {
            context.Response.ContentType = "application/json; charset=utf-8";
            var payload = JsonSerializer.Serialize(new
            {
                error = new
                {
                    code = SetupErrorCodes.AlreadyInitializedWebLocked,
                    message = _localizer[SetupErrorCodes.AlreadyInitializedWebLocked].Value
                }
            });
            await context.Response.WriteAsync(payload, context.RequestAborted);
            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        var title = System.Net.WebUtility.HtmlEncode(_localizer["Wizard:LockedTitle"].Value);
        var message = System.Net.WebUtility.HtmlEncode(_localizer["Wizard:LockedMessage"].Value);
        var html = $$"""
            <!DOCTYPE html>
            <html lang="{{CultureInfo.CurrentUICulture.Name}}">
            <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>{{title}}</title>
                <link rel="stylesheet" href="/css/setup-wizard.css" />
            </head>
            <body class="gsx-setup-body">
                <div class="gsx-setup-locked-card">
                    <div class="gsx-setup-lock-icon">&#128274;</div>
                    <h1>{{title}}</h1>
                    <p>{{message}}</p>
                    <a class="gsx-btn gsx-btn-primary" href="/">Return Home</a>
                </div>
            </body>
            </html>
            """;
        await context.Response.WriteAsync(html, context.RequestAborted);
    }

    private static void ApplyExplicitQueryCultureIfPresent(HttpContext context)
    {
        if (!context.Request.Query.TryGetValue("culture", out var rawCulture))
        {
            return;
        }

        var cultureName = rawCulture.ToString();
        if (string.IsNullOrWhiteSpace(cultureName))
        {
            return;
        }

        try
        {
            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
            // Ignore malformed culture query parameter.
        }
    }

    private static bool IsSetupPagePath(string path)
    {
        return string.Equals(path, SetupPagePath, StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/Setup/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsStaticOrFrameworkAsset(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        return path.StartsWith("/libs/", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/_content/", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/_framework/", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/__bundles/", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/css/", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/js/", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/images/", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(path, "/favicon.ico", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsApiRequest(HttpContext context, string path)
    {
        if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var accept = context.Request.Headers.Accept.ToString();
        if (!string.IsNullOrEmpty(accept) &&
            accept.Contains("application/json", StringComparison.OrdinalIgnoreCase) &&
            !accept.Contains("text/html", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
