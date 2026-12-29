using System;
using System.Linq;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Notifications;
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

    [Fact]
    public async Task DeviceNotificationRule_Should_Enforce_CronAndTimeZone_Invariants_And_Evaluate_Daily_Overnight_And_Weekday_Schedules()
    {
        // 1. Bidirectional Daily Window <-> Cron compilation & extraction
        NotificationScheduleCronHelper.TryBuildDailyWindowCron("08:00", "22:00", out var wholeHourCron).ShouldBeTrue();
        wholeHourCron.ShouldBe("* 8-21 * * *");
        NotificationScheduleCronHelper.TryExtractDailyWindow(wholeHourCron, out var s1, out var e1).ShouldBeTrue();
        s1.ShouldBe("08:00");
        e1.ShouldBe("22:00");

        NotificationScheduleCronHelper.TryBuildDailyWindowCron("08:30", "22:15", out var halfHourCron).ShouldBeTrue();
        halfHourCron.ShouldBe("30-59 8 * * *; * 9-21 * * *; 0-14 22 * * *");
        NotificationScheduleCronHelper.TryExtractDailyWindow(halfHourCron, out var s2, out var e2).ShouldBeTrue();
        s2.ShouldBe("08:30");
        e2.ShouldBe("22:15");

        NotificationScheduleCronHelper.TryBuildDailyWindowCron("22:00", "08:00", out var overnightCron).ShouldBeTrue();
        NotificationScheduleCronHelper.TryExtractDailyWindow(overnightCron, out var s3, out var e3).ShouldBeTrue();
        s3.ShouldBe("22:00");
        e3.ShouldBe("08:00");

        // Weekday-restricted Cron is NOT a simple daily window (must open in Custom Cron mode)
        NotificationScheduleCronHelper.TryExtractDailyWindow("* 9-17 * * 1-5", out _, out _).ShouldBeFalse();

        var deviceManager = GetRequiredService<DeviceManager>();

        await WithUnitOfWorkAsync(async () =>
        {
            var device = await deviceManager.CreateLanDeviceAsync(
                BambuLabPrinterTestConsts.UserAId,
                "01P00A391877123",
                "Cron Test P1S",
                "C12",
                "P1S",
                "192.168.1.60",
                "enc-code");

            // 2. All-day rule + non-whole-hour daily rule (08:30-22:15) + custom weekday Cron (* 9-17 * * MON-FRI)
            device.SetNotificationRules(
                new[]
                {
                    new DeviceNotificationRuleSpec(
                        PrinterNotificationTriggerState.HmsFault,
                        "Console",
                        true,
                        null,
                        null),
                    new DeviceNotificationRuleSpec(
                        PrinterNotificationTriggerState.Finish,
                        "Console",
                        true,
                        null,
                        null,
                        ActiveScheduleCron: halfHourCron,
                        TimeZoneId: "Asia/Shanghai"),
                    new DeviceNotificationRuleSpec(
                        PrinterNotificationTriggerState.Finish,
                        "FixedBuzz",
                        true,
                        null,
                        null,
                        ActiveScheduleCron: "* 9-17 * * MON-FRI",
                        TimeZoneId: "UTC")
                },
                () => Guid.NewGuid());

            var allDayRule = device.NotificationRules.Single(r => r.TriggerState == PrinterNotificationTriggerState.HmsFault);
            allDayRule.IsAllDay.ShouldBeTrue();
            allDayRule.ActiveScheduleCron.ShouldBeNull();
            allDayRule.TimeZoneId.ShouldBeNull();
            allDayRule.IsActiveAt(new DateTime(2026, 12, 26, 3, 15, 0)).ShouldBeTrue();

            var dayRule = device.NotificationRules.Single(r => r.TriggerState == PrinterNotificationTriggerState.Finish && r.ProviderName == "Console");
            dayRule.IsAllDay.ShouldBeFalse();
            dayRule.TimeZoneId.ShouldBe("Asia/Shanghai");
            dayRule.IsActiveAt(new DateTime(2026, 12, 25, 8, 29, 59)).ShouldBeFalse();
            dayRule.IsActiveAt(new DateTime(2026, 12, 25, 8, 30, 0)).ShouldBeTrue();
            dayRule.IsActiveAt(new DateTime(2026, 12, 25, 14, 0, 0)).ShouldBeTrue();
            dayRule.IsActiveAt(new DateTime(2026, 12, 25, 22, 14, 59)).ShouldBeTrue();
            dayRule.IsActiveAt(new DateTime(2026, 12, 25, 22, 15, 0)).ShouldBeFalse();

            var weekdayRule = device.NotificationRules.Single(r => r.TriggerState == PrinterNotificationTriggerState.Finish && r.ProviderName == "FixedBuzz");
            weekdayRule.IsAllDay.ShouldBeFalse();
            weekdayRule.TimeZoneId.ShouldBe("UTC");
            // 2026-12-25 is Friday; 2026-12-26 is Saturday
            weekdayRule.IsActiveAt(new DateTime(2026, 12, 25, 10, 0, 0)).ShouldBeTrue();
            weekdayRule.IsActiveAt(new DateTime(2026, 12, 25, 18, 0, 0)).ShouldBeFalse();
            weekdayRule.IsActiveAt(new DateTime(2026, 12, 26, 10, 0, 0)).ShouldBeFalse();

            // 3. Invalid Cron or invalid TimeZoneId must throw BusinessException
            var badCronEx = Should.Throw<BusinessException>(() =>
                device.SetNotificationRules(
                    new[]
                    {
                        new DeviceNotificationRuleSpec(
                            PrinterNotificationTriggerState.Finish,
                            "Console",
                            true,
                            null,
                            null,
                            ActiveScheduleCron: "* 25 * * *",
                            TimeZoneId: "UTC")
                    },
                    () => Guid.NewGuid()));
            badCronEx.Code.ShouldBe(BambuLabPrinterErrorCodes.Devices.InvalidNotificationScheduleCron);

            var badTzEx = Should.Throw<BusinessException>(() =>
                device.SetNotificationRules(
                    new[]
                    {
                        new DeviceNotificationRuleSpec(
                            PrinterNotificationTriggerState.Finish,
                            "Console",
                            true,
                            null,
                            null,
                            ActiveScheduleCron: "* 8-21 * * *",
                            TimeZoneId: "Mars/Olympus_Mons")
                    },
                    () => Guid.NewGuid()));
            badTzEx.Code.ShouldBe(BambuLabPrinterErrorCodes.Devices.InvalidNotificationTimeZone);
        });
    }

    [Fact]
    public async Task DeviceNotificationRule_Should_Enforce_And_Normalize_PrintProgress_Thresholds()
    {
        PrintProgressThresholdHelper.TryParse("75, 25%, 50; 25 100", out var parsedList, out var normalizedCsv).ShouldBeTrue();
        parsedList.ShouldBe(new[] { 25, 50, 75, 100 });
        normalizedCsv.ShouldBe("25,50,75,100");

        PrintProgressThresholdHelper.TryParse("0, 50", out _, out _).ShouldBeFalse();
        PrintProgressThresholdHelper.TryParse("50, 101", out _, out _).ShouldBeFalse();
        PrintProgressThresholdHelper.TryParse("abc", out _, out _).ShouldBeFalse();
        PrintProgressThresholdHelper.TryParse("   ", out _, out _).ShouldBeFalse();

        var deviceManager = GetRequiredService<DeviceManager>();

        await WithUnitOfWorkAsync(async () =>
        {
            var device = await deviceManager.CreateLanDeviceAsync(
                BambuLabPrinterTestConsts.UserAId,
                "01P00A391877124",
                "Progress Test P1S",
                "C12",
                "P1S",
                "192.168.1.61",
                "enc-code");

            device.SetNotificationRules(
                new[]
                {
                    new DeviceNotificationRuleSpec(
                        PrinterNotificationTriggerState.PrintProgress,
                        "Console",
                        true,
                        null,
                        null,
                        ProgressThresholds: "80, 20, 50, 20"),
                    new DeviceNotificationRuleSpec(
                        PrinterNotificationTriggerState.Finish,
                        "Console",
                        true,
                        null,
                        null,
                        ProgressThresholds: "50")
                },
                () => Guid.NewGuid());

            var progressRule = device.NotificationRules.Single(r => r.TriggerState == PrinterNotificationTriggerState.PrintProgress);
            progressRule.ProgressThresholds.ShouldBe("20,50,80");
            progressRule.GetProgressThresholdPercentages().ShouldBe(new[] { 20, 50, 80 });

            var finishRule = device.NotificationRules.Single(r => r.TriggerState == PrinterNotificationTriggerState.Finish);
            finishRule.ProgressThresholds.ShouldBeNull();
            finishRule.GetProgressThresholdPercentages().ShouldBeEmpty();

            var emptyThresholdsEx = Should.Throw<BusinessException>(() =>
                device.SetNotificationRules(
                    new[]
                    {
                        new DeviceNotificationRuleSpec(
                            PrinterNotificationTriggerState.PrintProgress,
                            "Console",
                            true,
                            null,
                            null,
                            ProgressThresholds: null)
                    },
                    () => Guid.NewGuid()));
            emptyThresholdsEx.Code.ShouldBe(BambuLabPrinterErrorCodes.Devices.InvalidNotificationProgressThresholds);

            var outOfRangeEx = Should.Throw<BusinessException>(() =>
                device.SetNotificationRules(
                    new[]
                    {
                        new DeviceNotificationRuleSpec(
                            PrinterNotificationTriggerState.PrintProgress,
                            "Console",
                            true,
                            null,
                            null,
                            ProgressThresholds: "25,120")
                    },
                    () => Guid.NewGuid()));
            outOfRangeEx.Code.ShouldBe(BambuLabPrinterErrorCodes.Devices.InvalidNotificationProgressThresholds);
        });
    }
}
