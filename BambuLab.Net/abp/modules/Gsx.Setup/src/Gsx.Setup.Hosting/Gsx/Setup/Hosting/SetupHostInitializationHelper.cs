using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Gsx.Setup.State;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Settings;

namespace Gsx.Setup.Hosting;

public static class SetupHostInitializationHelper
{
    public const string DefaultSetupSettingsRelativePath = "App_Data/appsettings.setup.json";

    public static WebApplicationBuilder AddSetupJsonConfiguration(
        this WebApplicationBuilder builder,
        string relativePath = DefaultSetupSettingsRelativePath)
    {
        var fullPath = Path.Combine(builder.Environment.ContentRootPath, relativePath);
        builder.Configuration.AddJsonFile(fullPath, optional: true, reloadOnChange: false);
        return builder;
    }

    public static async Task SeedWhenInitializedOrEnterSafeModeAsync(
        ApplicationInitializationContext context,
        Func<IServiceProvider, Task>? customDatabaseInitializer = null)
    {
        using var scope = context.ServiceProvider.CreateScope();
        var sp = scope.ServiceProvider;
        var stateStore = sp.GetRequiredService<ISetupStateStore>();
        var diagnostics = sp.GetRequiredService<ISetupRuntimeDiagnostics>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Gsx.Setup.Hosting");

        var state = await stateStore.GetAsync();
        if (!state.IsInitialized)
        {
            logger.LogInformation(
                "System has not been initialized yet. Skipping startup database seeding and entering Setup Mode.");
            return;
        }

        try
        {
            if (customDatabaseInitializer != null)
            {
                await customDatabaseInitializer(sp);
            }

            var seeder = sp.GetService<IDataSeeder>();
            if (seeder != null)
            {
                await seeder.SeedAsync();
            }

            diagnostics.ClearSafeMode();
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Database startup initialization/seeding failed. Host is staying alive in Safe Mode so gsx-setup CLI can repair configuration.");
            diagnostics.EnterSafeMode(ex.Message, ex);
        }
    }
}
