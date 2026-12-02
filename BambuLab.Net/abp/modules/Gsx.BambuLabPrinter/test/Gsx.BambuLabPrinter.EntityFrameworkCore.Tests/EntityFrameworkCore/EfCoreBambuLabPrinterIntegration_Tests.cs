using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Security;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace Gsx.BambuLabPrinter.EntityFrameworkCore;

public class EfCoreDomainInvariant_Tests : BambuLabDomainInvariant_Tests<BambuLabPrinterEntityFrameworkCoreTestModule>
{
}

public class EfCoreAppServiceAndConcurrency_Tests : BambuLabPrinterAppServiceAndConcurrency_Tests<BambuLabPrinterEntityFrameworkCoreTestModule>
{
}

public class EfCoreMultiTenancyAndRepository_Tests : BambuLabPrinterEntityFrameworkCoreTestBase
{
    [Fact]
    public async Task MultiTenant_And_SoftDelete_Filters_Should_Isolate_Devices_Cleanly()
    {
        var currentTenant = GetRequiredService<ICurrentTenant>();
        var deviceManager = GetRequiredService<DeviceManager>();
        var deviceRepo = GetRequiredService<IDeviceRepository>();

        // Same serial in Tenant 1 and Tenant 2 should both succeed without collision
        using (currentTenant.Change(BambuLabPrinterTestConsts.Tenant1Id))
        {
            await WithUnitOfWorkAsync(async () =>
            {
                var d1 = await deviceManager.CreateLanDeviceAsync(
                    BambuLabPrinterTestConsts.UserAId,
                    "09400A00001111",
                    "Tenant1 H2D",
                    "O1D",
                    "H2D",
                    "10.0.1.10",
                    "enc-1");
                await deviceRepo.InsertAsync(d1, autoSave: true);
            });
        }

        using (currentTenant.Change(BambuLabPrinterTestConsts.Tenant2Id))
        {
            await WithUnitOfWorkAsync(async () =>
            {
                var countBefore = await deviceRepo.GetCountAsync();
                countBefore.ShouldBe(0);

                var d2 = await deviceManager.CreateLanDeviceAsync(
                    BambuLabPrinterTestConsts.UserAId,
                    "09400A00001111",
                    "Tenant2 H2D",
                    "O1D",
                    "H2D",
                    "10.0.2.10",
                    "enc-2");
                await deviceRepo.InsertAsync(d2, autoSave: true);

                var list = await deviceRepo.GetListAsync(sorting: "name asc");
                list.Count.ShouldBe(1);
                list[0].Name.ShouldBe("Tenant2 H2D");

                // Soft-delete allows re-registering the same serial in the same tenant
                await deviceRepo.DeleteAsync(d2, autoSave: true);
                (await deviceRepo.ExistsAsync("09400A00001111")).ShouldBeFalse();

                var reAdded = await deviceManager.CreateLanDeviceAsync(
                    BambuLabPrinterTestConsts.UserAId,
                    "09400A00001111",
                    "Tenant2 H2D Rebound",
                    "O1D",
                    "H2D",
                    "10.0.2.11",
                    "enc-3");
                await deviceRepo.InsertAsync(reAdded, autoSave: true);
            });
        }
    }
}
