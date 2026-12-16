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
    public class BambuLabPrinterSetupOptions
    {
        public string ConnectionStringName { get; set; } = "Default";

        public Func<DbContextOptionsBuilder> DbContextOptionsBuilderFactory { get; set; } =
            () => new DbContextOptionsBuilder();

        public Func<DbContextOptions, DbContext>? DbContextFactory { get; set; }

        public bool EnableHotReloadOnDatabaseChange { get; set; } = true;

        public void UseDbContext<TDbContext>(Func<DbContextOptions<TDbContext>, TDbContext> factory)
            where TDbContext : DbContext
        {
            DbContextOptionsBuilderFactory = () => new DbContextOptionsBuilder<TDbContext>();
            DbContextFactory = opts => factory((DbContextOptions<TDbContext>)opts);
        }
    }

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

    /// <summary>
    /// Prevents ABP's default IdentityDataSeeder from re-creating a default 'admin' user with weak
    /// credentials on subsequent restarts when the primary administrator was configured with a custom username.
    /// </summary>
    public class SetupAwareIdentityDataSeeder : IIdentityDataSeeder
    {
        private readonly IdentityDataSeeder _innerSeeder;
        private readonly IdentityRoleManager _roleManager;
        private readonly IdentityUserManager _userManager;
        private readonly Volo.Abp.MultiTenancy.ICurrentTenant _currentTenant;

        public SetupAwareIdentityDataSeeder(
            IdentityDataSeeder innerSeeder,
            IdentityRoleManager roleManager,
            IdentityUserManager userManager,
            Volo.Abp.MultiTenancy.ICurrentTenant currentTenant)
        {
            _innerSeeder = innerSeeder;
            _roleManager = roleManager;
            _userManager = userManager;
            _currentTenant = currentTenant;
        }

        public virtual async System.Threading.Tasks.Task<IdentityDataSeedResult> SeedAsync(
            string adminEmail,
            string adminPassword,
            Guid? tenantId = null,
            string? adminUserName = null)
        {
            using (_currentTenant.Change(tenantId))
            {
                var adminRole = await _roleManager.FindByNameAsync("admin");
                if (adminRole != null)
                {
                    var existingAdmins = await _userManager.GetUsersInRoleAsync("admin");
                    if (existingAdmins.Count > 0)
                    {
                        return new IdentityDataSeedResult();
                    }
                }
            }

            return await _innerSeeder.SeedAsync(adminEmail, adminPassword, tenantId, adminUserName);
        }
    }
}

namespace Gsx.BambuLabPrinter.Setup.Localization
{
    [LocalizationResourceName("BambuLabPrinterSetup")]
    public class BambuLabPrinterSetupResource
    {
    }
}
