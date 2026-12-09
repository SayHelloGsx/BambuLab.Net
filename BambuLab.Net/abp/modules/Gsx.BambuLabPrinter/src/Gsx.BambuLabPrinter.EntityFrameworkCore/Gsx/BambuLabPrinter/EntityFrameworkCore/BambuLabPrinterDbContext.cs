using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Users;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;

namespace Gsx.BambuLabPrinter.EntityFrameworkCore;

[ConnectionStringName(BambuLabPrinterDbProperties.ConnectionStringName)]
public class BambuLabPrinterDbContext : AbpDbContext<BambuLabPrinterDbContext>, IBambuLabPrinterDbContext
{
    public DbSet<BambuLabPrinterUser> Users { get; set; } = null!;
    public DbSet<BambuLabAccount> BambuLabAccounts { get; set; } = null!;
    public DbSet<Device> Devices { get; set; } = null!;
    public DbSet<DeviceNotificationRule> DeviceNotificationRules { get; set; } = null!;

    public BambuLabPrinterDbContext(DbContextOptions<BambuLabPrinterDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ConfigureBambuLabPrinter();
    }
}
