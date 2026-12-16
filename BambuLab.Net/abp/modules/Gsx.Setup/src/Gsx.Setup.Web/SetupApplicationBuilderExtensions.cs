using Gsx.Setup.Localization;
using Gsx.Setup.Web.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.Mvc.Localization;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared;
using Volo.Abp.Modularity;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.Setup.Web;

public static class SetupApplicationBuilderExtensions
{
    public static IApplicationBuilder UseSetupEnforcement(this IApplicationBuilder app)
    {
        return app.UseMiddleware<SetupEnforcementMiddleware>();
    }
}
