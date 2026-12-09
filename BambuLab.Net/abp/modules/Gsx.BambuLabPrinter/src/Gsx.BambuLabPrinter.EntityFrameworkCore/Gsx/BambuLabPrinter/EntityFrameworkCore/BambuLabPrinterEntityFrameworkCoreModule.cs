using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.DependencyInjection;
using Volo.Abp.Modularity;

namespace Gsx.BambuLabPrinter.EntityFrameworkCore;

[DependsOn(
    typeof(BambuLabPrinterDomainModule),
    typeof(AbpEntityFrameworkCoreModule)
)]
public class BambuLabPrinterEntityFrameworkCoreModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddAbpDbContext<BambuLabPrinterDbContext>(options =>
        {
            options.AddRepository<BambuLabAccount, EfCoreBambuLabAccountRepository>();
            options.AddRepository<Device, EfCoreDeviceRepository>();
            options.AddRepository<BambuLabPrinterUser, EfCoreBambuLabPrinterUserRepository>();

            options.Entity<Device>(entityOptions =>
            {
                entityOptions.DefaultWithDetailsFunc = query => query.Include(x => x.NotificationRules);
            });
        });
    }
}
