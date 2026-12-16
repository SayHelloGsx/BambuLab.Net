using System;
using Gsx.BambuLabPrinter.Setup.Database;
using Gsx.BambuLabPrinter.Setup.Localization;
using Gsx.Setup;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Identity;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement.Identity;
using Volo.Abp.Validation.Localization;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.BambuLabPrinter.Setup
{
    [DependsOn(
        typeof(SetupDomainModule),
        typeof(AbpIdentityDomainModule),
        typeof(AbpPermissionManagementDomainIdentityModule),
        typeof(AbpEntityFrameworkCoreSqliteModule),
        typeof(AbpEntityFrameworkCorePostgreSqlModule)
    )]
    public class BambuLabPrinterSetupModule : AbpModule
    {
        public override void ConfigureServices(ServiceConfigurationContext context)
        {
            Configure<AbpVirtualFileSystemOptions>(options =>
            {
                options.FileSets.AddEmbedded<BambuLabPrinterSetupModule>();
            });

            Configure<AbpLocalizationOptions>(options =>
            {
                options.Resources
                    .Add<BambuLabPrinterSetupResource>("zh-Hans")
                    .AddBaseTypes(typeof(AbpValidationResource))
                    .AddVirtualJson("/Gsx/BambuLabPrinter/Setup/Localization/BambuLabPrinterSetup");
            });

            context.Services.Replace(
                ServiceDescriptor.Transient<IIdentityDataSeeder, SetupAwareIdentityDataSeeder>());
        }
    }
}
