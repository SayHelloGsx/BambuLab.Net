using System;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.EntityFrameworkCore;
using Gsx.BambuLabPrinter.Migrations;
using Gsx.BambuLabPrinter.MultiTenancy;
using Gsx.BambuLabPrinter.Notifications.Email;
using Gsx.BambuLabPrinter.Notifications.MiHome;
using Gsx.BambuLabPrinter.Setup;
using Gsx.BambuLabPrinter.Setup.Database;
using Gsx.BambuLabPrinter.Web;
using Gsx.MiHome;
using Gsx.MiHome.EntityFrameworkCore;
using Gsx.MiHome.Web;
using Gsx.Setup;
using Gsx.Setup.Hosting;
using Gsx.Setup.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;
using Volo.Abp;
using Volo.Abp.Account;
using Volo.Abp.Account.Web;
using Volo.Abp.AspNetCore.Mvc.AntiForgery;
using Volo.Abp.AspNetCore.Mvc.UI.Bundling;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.LeptonXLite;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.LeptonXLite.Bundling;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared;
using Volo.Abp.AspNetCore.Serilog;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.Autofac;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.FeatureManagement;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.Identity.Web;
using Volo.Abp.Localization;
using Volo.Abp.MailKit;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.PermissionManagement;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.HttpApi;
using Volo.Abp.PermissionManagement.Identity;
using Volo.Abp.SettingManagement;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.Web;
using Volo.Abp.Swashbuckle;
using Volo.Abp.TenantManagement;
using Volo.Abp.TenantManagement.EntityFrameworkCore;
using Volo.Abp.TenantManagement.Web;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Ui.Branding;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.BambuLabPrinter;

[DependsOn(
    typeof(BambuLabPrinterWebModule),
    typeof(BambuLabPrinterApplicationModule),
    typeof(BambuLabPrinterHttpApiModule),
    typeof(BambuLabPrinterUnifiedEntityFrameworkCoreModule),
    typeof(BambuLabPrinterEntityFrameworkCoreModule),
    typeof(MiHomeWebModule),
    typeof(MiHomeApplicationModule),
    typeof(MiHomeHttpApiModule),
    typeof(MiHomeEntityFrameworkCoreModule),
    typeof(BambuLabPrinterNotificationsMiHomeModule),
    typeof(BambuLabPrinterNotificationsEmailModule),
    typeof(SetupApplicationModule),
    typeof(SetupHttpApiModule),
    typeof(SetupWebModule),
    typeof(SetupHostingModule),
    typeof(BambuLabPrinterSetupModule),
    typeof(AbpAuditLoggingEntityFrameworkCoreModule),
    typeof(AbpAutofacModule),
    typeof(AbpAccountWebModule),
    typeof(AbpAccountApplicationModule),
    typeof(AbpAccountHttpApiModule),
    typeof(AbpEntityFrameworkCoreSqliteModule),
    typeof(AbpEntityFrameworkCorePostgreSqlModule),
    typeof(AbpSettingManagementWebModule),
    typeof(AbpSettingManagementApplicationModule),
    typeof(AbpSettingManagementHttpApiModule),
    typeof(AbpSettingManagementEntityFrameworkCoreModule),
    typeof(AbpPermissionManagementEntityFrameworkCoreModule),
    typeof(AbpPermissionManagementApplicationModule),
    typeof(AbpPermissionManagementHttpApiModule),
    typeof(AbpIdentityWebModule),
    typeof(AbpIdentityApplicationModule),
    typeof(AbpIdentityHttpApiModule),
    typeof(AbpIdentityEntityFrameworkCoreModule),
    typeof(AbpPermissionManagementDomainIdentityModule),
    typeof(AbpFeatureManagementWebModule),
    typeof(AbpFeatureManagementApplicationModule),
    typeof(AbpFeatureManagementHttpApiModule),
    typeof(AbpFeatureManagementEntityFrameworkCoreModule),
    typeof(AbpTenantManagementWebModule),
    typeof(AbpTenantManagementApplicationModule),
    typeof(AbpTenantManagementHttpApiModule),
    typeof(AbpTenantManagementEntityFrameworkCoreModule),
    typeof(AbpAspNetCoreMvcUiLeptonXLiteThemeModule),
    typeof(AbpAspNetCoreSerilogModule),
    typeof(AbpMailKitModule),
    typeof(AbpSwashbuckleModule)
)]
public class BambuLabPrinterWebUnifiedModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var hostingEnvironment = context.Services.GetHostingEnvironment();
        var configuration = context.Services.GetConfiguration();

        Configure<SetupOptions>(options =>
        {
            options.ApplicationName = "BambuLab.Net";
        });

        Configure<BambuLabPrinterSetupOptions>(options =>
        {
            options.UseDbContext<UnifiedDbContext>(dbOpts => new UnifiedDbContext(dbOpts));
            options.MapMigrationsAssembly(
                SqliteSetupDatabaseProvider.ProviderName,
                BambuLabPrinterSqliteMigrationsConsts.AssemblyName);
            options.MapMigrationsAssembly(
                PostgreSqlSetupDatabaseProvider.ProviderName,
                BambuLabPrinterPostgreSqlMigrationsConsts.AssemblyName);
        });

        SetupDatabaseProviderHelper.ConfigureHostDatabase(context, configuration);
        ConfigurePreSetupDatabaseBypass(context.Services);

        if (hostingEnvironment.IsDevelopment())
        {
            Configure<AbpVirtualFileSystemOptions>(options =>
            {
                options.FileSets.ReplaceEmbeddedByPhysical<BambuLabPrinterDomainSharedModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.BambuLabPrinter.Domain.Shared"));
                options.FileSets.ReplaceEmbeddedByPhysical<BambuLabPrinterDomainModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.BambuLabPrinter.Domain"));
                options.FileSets.ReplaceEmbeddedByPhysical<BambuLabPrinterApplicationContractsModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.BambuLabPrinter.Application.Contracts"));
                options.FileSets.ReplaceEmbeddedByPhysical<BambuLabPrinterApplicationModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.BambuLabPrinter.Application"));
                options.FileSets.ReplaceEmbeddedByPhysical<BambuLabPrinterWebModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.BambuLabPrinter.Web"));
                options.FileSets.ReplaceEmbeddedByPhysical<MiHomeDomainSharedModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}Gsx.MiHome{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.MiHome.Domain.Shared"));
                options.FileSets.ReplaceEmbeddedByPhysical<MiHomeDomainModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}Gsx.MiHome{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.MiHome.Domain"));
                options.FileSets.ReplaceEmbeddedByPhysical<MiHomeApplicationContractsModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}Gsx.MiHome{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.MiHome.Application.Contracts"));
                options.FileSets.ReplaceEmbeddedByPhysical<MiHomeApplicationModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}Gsx.MiHome{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.MiHome.Application"));
                options.FileSets.ReplaceEmbeddedByPhysical<MiHomeWebModule>(
                    Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}Gsx.MiHome{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.MiHome.Web"));

                var setupSharedDir = Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}Gsx.Setup{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.Setup.Domain.Shared");
                if (Directory.Exists(setupSharedDir))
                {
                    options.FileSets.ReplaceEmbeddedByPhysical<SetupDomainSharedModule>(setupSharedDir);
                }

                var setupWebDir = Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}Gsx.Setup{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.Setup.Web");
                if (Directory.Exists(setupWebDir))
                {
                    options.FileSets.ReplaceEmbeddedByPhysical<SetupWebModule>(setupWebDir);
                }

                var printerSetupDir = Path.Combine(hostingEnvironment.ContentRootPath, $"..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}..{Path.DirectorySeparatorChar}Gsx.BambuLabPrinter.Setup{Path.DirectorySeparatorChar}src{Path.DirectorySeparatorChar}Gsx.BambuLabPrinter.Setup");
                if (Directory.Exists(printerSetupDir))
                {
                    options.FileSets.ReplaceEmbeddedByPhysical<BambuLabPrinterSetupModule>(printerSetupDir);
                }
            });
        }

        context.Services.AddAbpSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = "BambuLabPrinter API", Version = "v1" });
            options.DocInclusionPredicate((_, _) => true);
            options.CustomSchemaIds(type => type.FullName);
        });

        Configure<AbpLocalizationOptions>(options =>
        {
            options.Languages.Clear();
            options.Languages.Add(new LanguageInfo("zh-Hans", "zh-Hans", "简体中文"));
            options.Languages.Add(new LanguageInfo("en", "en", "English"));
        });

        Configure<AbpBundlingOptions>(options =>
        {
            options.StyleBundles.Configure(
                LeptonXLiteThemeBundles.Styles.Global,
                bundle =>
                {
                    bundle.AddFiles("/global-styles.css");
                });
        });

        Configure<AbpMultiTenancyOptions>(options =>
        {
            options.IsEnabled = MultiTenancyConsts.IsEnabled;
        });

        Configure<AbpAntiForgeryOptions>(options =>
        {
            options.TokenCookie.SameSite = SameSiteMode.Lax;
            options.TokenCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        });

        Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });
    }

    private static void ConfigurePreSetupDatabaseBypass(IServiceCollection services)
    {
        services.ConfigureWhenUninitialized<PermissionManagementOptions>(options =>
        {
            options.SaveStaticPermissionsToDatabase = false;
            options.IsDynamicPermissionStoreEnabled = false;
        });

        services.ConfigureWhenUninitialized<FeatureManagementOptions>(options =>
        {
            options.SaveStaticFeaturesToDatabase = false;
            options.IsDynamicFeatureStoreEnabled = false;
        });

        services.ConfigureWhenUninitialized<SettingManagementOptions>(options =>
        {
            options.SaveStaticSettingsToDatabase = false;
            options.IsDynamicSettingStoreEnabled = false;
        });

        services.ConfigureWhenUninitialized<AbpBackgroundWorkerOptions>(options =>
        {
            options.IsEnabled = false;
        });

        services.ConfigureWhenUninitialized<BambuLabPrinterOptions>(options =>
        {
            options.EnableBackgroundWorker = false;
        });
    }

    public override async Task OnApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        var app = context.GetApplicationBuilder();
        var env = context.GetEnvironment();

        app.UseForwardedHeaders();

        if (env.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseErrorPage();
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.MapAbpStaticAssets();
        app.UseRouting();
        app.UseSetupEnforcement();
        app.UseAuthentication();

        if (MultiTenancyConsts.IsEnabled)
        {
            app.UseMultiTenancy();
        }

        app.UseAbpRequestLocalization();
        app.UseAuthorization();

        app.UseSwagger();
        app.UseAbpSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "BambuLabPrinter API");
        });

        app.UseAuditing();
        app.UseAbpSerilogEnrichers();
        app.UseConfiguredEndpoints();

        await SetupHostInitializationHelper.SeedWhenInitializedOrEnterSafeModeAsync(
            context,
            async sp =>
            {
                var db = sp.GetRequiredService<UnifiedDbContext>();
                var provider = SetupDatabaseProviderHelper.ResolveActiveProvider(
                    sp.GetRequiredService<IConfiguration>(),
                    sp.GetServices<ISetupDatabaseProvider>());
                await provider.InitializeSchemaAsync(db);
            });
    }
}
