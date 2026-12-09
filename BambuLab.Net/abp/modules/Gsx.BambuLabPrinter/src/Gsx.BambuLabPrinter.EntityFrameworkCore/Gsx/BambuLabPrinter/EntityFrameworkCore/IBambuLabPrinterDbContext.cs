using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Users;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;

namespace Gsx.BambuLabPrinter.EntityFrameworkCore;

[ConnectionStringName(BambuLabPrinterDbProperties.ConnectionStringName)]
public interface IBambuLabPrinterDbContext : IEfCoreDbContext
{
    DbSet<BambuLabPrinterUser> Users { get; }
    DbSet<BambuLabAccount> BambuLabAccounts { get; }
    DbSet<Device> Devices { get; }
    DbSet<DeviceNotificationRule> DeviceNotificationRules { get; }
}
