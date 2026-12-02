using System;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Security;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Modularity;
using Xunit;

namespace Gsx.BambuLabPrinter;

public abstract class BambuLabDomainInvariant_Tests<TStartupModule> : BambuLabPrinterDomainTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    [Fact]
    public async Task AccountManager_Should_Reject_Duplicate_Account_In_Same_CloudRegion()
    {
        var manager = GetRequiredService<BambuLabAccountManager>();
        var repo = GetRequiredService<IBambuLabAccountRepository>();

        await WithUnitOfWorkAsync(async () =>
        {
            var acc1 = await manager.CreateAsync(
                BambuLabPrinterTestConsts.UserAId,
                "maker@bambulab.cn",
                BambuLabCloudTypeEnum.China,
                BambuAccountLoginMethod.Password,
                "u_10001",
                "enc-pw",
                "enc-token",
                "enc-refresh",
                DateTime.UtcNow.AddDays(7));

            await repo.InsertAsync(acc1, autoSave: true);

            await Should.ThrowAsync<BambuLabAccountAlreadyExistsException>(() =>
                manager.CreateAsync(
                    BambuLabPrinterTestConsts.UserBId,
                    "maker@bambulab.cn",
                    BambuLabCloudTypeEnum.China,
                    BambuAccountLoginMethod.AccessToken,
                    "u_10002",
                    null,
                    "enc-token-2",
                    null,
                    null));
        });
    }

    [Fact]
    public async Task Device_Domain_Should_Enforce_Cloud_Lan_And_Hybrid_Invariants()
    {
        var deviceManager = GetRequiredService<DeviceManager>();
        var deviceRepo = GetRequiredService<IDeviceRepository>();

        await WithUnitOfWorkAsync(async () =>
        {
            // LAN device cannot switch to Cloud mode without an AccountId
            var lanDevice = await deviceManager.CreateLanDeviceAsync(
                BambuLabPrinterTestConsts.UserAId,
                "01P00A391899999",
                "LAN P1S",
                "C12",
                "P1S",
                "192.168.1.50",
                "enc-code-12345678",
                autoConnect: true);

            await deviceRepo.InsertAsync(lanDevice, autoSave: true);

            var cloudEx = Should.Throw<BusinessException>(() =>
                lanDevice.ConfigureConnection(PrinterConnectionMode.Cloud, null, null));
            cloudEx.Code.ShouldBe(BambuLabPrinterErrorCodes.Devices.CloudAccountRequired);

            // LAN mode requires IP address
            var lanEx = Should.Throw<BusinessException>(() =>
                lanDevice.ConfigureConnection(PrinterConnectionMode.Lan, "", "enc-code"));
            lanEx.Code.ShouldBe(BambuLabPrinterErrorCodes.Devices.LanConfigurationRequired);

            // Disabling device automatically turns off AutoConnect
            lanDevice.SetEnabled(false);
            lanDevice.IsEnabled.ShouldBeFalse();
            lanDevice.AutoConnect.ShouldBeFalse();

            // Duplicate serial rejected
            await Should.ThrowAsync<DeviceAlreadyExistsException>(() =>
                deviceManager.CreateLanDeviceAsync(
                    BambuLabPrinterTestConsts.UserAId,
                    "01P00A391899999",
                    "Duplicate P1S",
                    "C12",
                    "P1S",
                    "192.168.1.51",
                    "enc-code"));
        });
    }
}
