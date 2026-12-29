using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BambuLab.Sdk;
using BambuLab.Sdk.Models;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Events;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Runtime;
using Gsx.BambuLabPrinter.Security;
using Gsx.BambuLabPrinter.Settings;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Data;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Validation;
using Xunit;

namespace Gsx.BambuLabPrinter;

public abstract class BambuLabPrinterAppServiceAndConcurrency_Tests<TStartupModule>
    : BambuLabPrinterApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IBambuLabAccountAppService _accountAppService;
    private readonly IDeviceAppService _deviceAppService;
    private readonly IPrinterRuntimeAppService _runtimeAppService;
    private readonly IBambuLabAccountRepository _accountRepository;
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    protected BambuLabPrinterAppServiceAndConcurrency_Tests()
    {
        _accountAppService = GetRequiredService<IBambuLabAccountAppService>();
        _deviceAppService = GetRequiredService<IDeviceAppService>();
        _runtimeAppService = GetRequiredService<IPrinterRuntimeAppService>();
        _accountRepository = GetRequiredService<IBambuLabAccountRepository>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    [Fact]
    public async Task BindAccount_Supports_VerifyCodeChallenge_TokenLogin_And_EncryptsSecretsAtRest()
    {
        // 1. Two-step verification code challenge
        var step1 = await _accountAppService.BindAsync(new CreateBambuLabAccountDto
        {
            Account = "challenge@bambulab.cn",
            CloudType = BambuLabCloudTypeEnum.China,
            LoginMethod = BambuAccountLoginMethod.Password,
            Password = "my-raw-password"
        });
        step1.Status.ShouldBe(AccountBindResultStatus.VerificationCodeRequired);

        var step2 = await _accountAppService.BindAsync(new CreateBambuLabAccountDto
        {
            Account = "challenge@bambulab.cn",
            CloudType = BambuLabCloudTypeEnum.China,
            LoginMethod = BambuAccountLoginMethod.Password,
            Password = "my-raw-password",
            VerificationCode = "888666"
        });
        step2.Status.ShouldBe(AccountBindResultStatus.Succeeded);
        step2.Account.ShouldNotBeNull();
        step2.Account!.UserName.ShouldBe("u_88001122");
        step2.Account.HasValidSession.ShouldBeTrue();
        step2.Account.ConcurrencyStamp.ShouldNotBeNullOrWhiteSpace();

        // Verify raw secret is encrypted at rest in DB
        await WithUnitOfWorkAsync(async () =>
        {
            var persisted = await _accountRepository.GetAsync(step2.Account.Id);
            persisted.EncryptedPassword.ShouldNotBeNullOrWhiteSpace();
            persisted.EncryptedPassword.ShouldNotBe("my-raw-password");
            persisted.EncryptedAccessToken.ShouldNotBe("fake-cloud-access-token");
        });

        // 2. Direct AccessToken login (for OAuth / WeChat accounts)
        var tokenBound = await _accountAppService.BindAsync(new CreateBambuLabAccountDto
        {
            Account = "wechat-oauth-user",
            CloudType = BambuLabCloudTypeEnum.China,
            LoginMethod = BambuAccountLoginMethod.AccessToken,
            AccessToken = "oauth-direct-token"
        });
        tokenBound.Status.ShouldBe(AccountBindResultStatus.Succeeded);
        tokenBound.Account!.LoginMethod.ShouldBe(BambuAccountLoginMethod.AccessToken);
    }

    [Fact]
    public async Task OwnershipIsolation_BlocksOtherUsers_While_ManageAll_Penetrates()
    {
        // User A binds an account and imports a cloud printer
        var bound = await _accountAppService.BindAsync(new CreateBambuLabAccountDto
        {
            Account = "owner-a@bambulab.cn",
            CloudType = BambuLabCloudTypeEnum.China,
            LoginMethod = BambuAccountLoginMethod.AccessToken,
            AccessToken = "token-a"
        });

        var imported = await _deviceAppService.ImportFromCloudAsync(new ImportCloudDevicesDto
        {
            AccountId = bound.Account!.Id,
            Items = new List<CloudDeviceImportItemDto>
            {
                new() { Serial = "00M09A35018888", LanIpAddress = "192.168.1.99", AutoConnect = false }
            }
        });
        imported.Count.ShouldBe(1);
        imported[0].ConnectionMode.ShouldBe(PrinterConnectionMode.Hybrid);

        // Switch to User B (without ManageAll) -> denied on GetAsync and invisible in GetListAsync
        using (_principalAccessor.Change(BambuLabPrinterTestConsts.CreatePrincipal(BambuLabPrinterTestConsts.UserBId, "userB", manageAll: false)))
        {
            var listForB = await _deviceAppService.GetListAsync(new DeviceGetListInput());
            listForB.TotalCount.ShouldBe(0);

            var ex = await Should.ThrowAsync<BusinessException>(() => _deviceAppService.GetAsync(imported[0].Id));
            ex.Code.ShouldBe(BambuLabPrinterErrorCodes.Devices.NotOwner);

            var accEx = await Should.ThrowAsync<BusinessException>(() => _accountAppService.GetAsync(bound.Account.Id));
            accEx.Code.ShouldBe(BambuLabPrinterErrorCodes.Accounts.NotOwner);
        }

        // Switch to Admin with ManageAll -> can view and manage User A's account and printer
        using (_principalAccessor.Change(BambuLabPrinterTestConsts.CreatePrincipal(BambuLabPrinterTestConsts.AdminUserId, "fleetAdmin", manageAll: true)))
        {
            var allDevices = await _deviceAppService.GetListAsync(new DeviceGetListInput());
            allDevices.TotalCount.ShouldBe(1);

            var adminRead = await _deviceAppService.GetAsync(imported[0].Id);
            adminRead.Serial.ShouldBe("00M09A35018888");
        }

        // Principal without Devices.Control permission is blocked by AuthorizationInterceptor
        using (_principalAccessor.Change(BambuLabPrinterTestConsts.CreatePrincipal(BambuLabPrinterTestConsts.UserAId, "userA", denyControl: true)))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(() =>
                _runtimeAppService.SetChamberLightAsync(imported[0].Id, new SetChamberLightInput { TurnOn = true }));
        }
    }

    [Fact]
    public async Task OptimisticConcurrency_TwoWriters_On_Account_And_Device_Throws_AbpDbConcurrencyException()
    {
        // --- 1. BambuLabAccount two-writer concurrency check ---
        var createdAcc = (await _accountAppService.BindAsync(new CreateBambuLabAccountDto
        {
            Account = "concurrency@bambulab.cn",
            CloudType = BambuLabCloudTypeEnum.China,
            LoginMethod = BambuAccountLoginMethod.AccessToken,
            AccessToken = "initial-token"
        })).Account!;

        var accWriterA = await _accountAppService.GetAsync(createdAcc.Id);
        var accWriterB = await _accountAppService.GetAsync(createdAcc.Id);
        accWriterA.ConcurrencyStamp.ShouldBe(accWriterB.ConcurrencyStamp);

        // Writer A commits first -> receives refreshed ConcurrencyStamp
        var updatedAccA = await _accountAppService.UpdateCredentialsAsync(createdAcc.Id, new UpdateBambuLabAccountDto
        {
            LoginMethod = BambuAccountLoginMethod.AccessToken,
            AccessToken = "writer-a-token",
            ConcurrencyStamp = accWriterA.ConcurrencyStamp
        });
        updatedAccA.Account!.ConcurrencyStamp.ShouldNotBe(accWriterA.ConcurrencyStamp);

        // Writer B submits stale stamp -> MUST throw AbpDbConcurrencyException
        await Should.ThrowAsync<AbpDbConcurrencyException>(() =>
            _accountAppService.UpdateCredentialsAsync(createdAcc.Id, new UpdateBambuLabAccountDto
            {
                LoginMethod = BambuAccountLoginMethod.AccessToken,
                AccessToken = "writer-b-stale-token",
                ConcurrencyStamp = accWriterB.ConcurrencyStamp
            }));

        // --- 2. Device two-writer concurrency check ---
        var createdDev = await _deviceAppService.CreateLanDeviceAsync(new CreateLanDeviceDto
        {
            Serial = "03900A12345678",
            Name = "Original A1",
            ModelName = "N2S",
            ProductName = "A1",
            IpAddress = "192.168.1.120",
            AccessCode = "87654321",
            AutoConnect = false
        });

        var devWriterA = await _deviceAppService.GetAsync(createdDev.Id);
        var devWriterB = await _deviceAppService.GetAsync(createdDev.Id);

        var updatedDevA = await _deviceAppService.UpdateAsync(createdDev.Id, new UpdateDeviceDto
        {
            Name = "Writer A Renamed A1",
            IsEnabled = true,
            AutoConnect = true,
            ConcurrencyStamp = devWriterA.ConcurrencyStamp
        });
        updatedDevA.ConcurrencyStamp.ShouldNotBe(devWriterA.ConcurrencyStamp);

        await Should.ThrowAsync<AbpDbConcurrencyException>(() =>
            _deviceAppService.UpdateAsync(createdDev.Id, new UpdateDeviceDto
            {
                Name = "Writer B Stale Rename",
                IsEnabled = true,
                AutoConnect = false,
                ConcurrencyStamp = devWriterB.ConcurrencyStamp
            }));
    }

    [Fact]
    public async Task PrinterRuntime_OrchestratesControls_ReadsSnapshot_And_PublishesDistributedFinishedEvent()
    {
        var dev = await _deviceAppService.CreateLanDeviceAsync(new CreateLanDeviceDto
        {
            Serial = "01P00A39187777",
            Name = "Workbench P1S",
            ModelName = "C12",
            ProductName = "P1S",
            IpAddress = "192.168.1.77",
            AccessCode = "11223344",
            AutoConnect = false
        });

        PrintJobFinishedEto? receivedFinishEto = null;
        var distributedBus = GetRequiredService<IDistributedEventBus>();
        using var sub = distributedBus.Subscribe<PrintJobFinishedEto>(eto =>
        {
            receivedFinishEto = eto;
            return Task.CompletedTask;
        });

        var telemetry = await _runtimeAppService.ConnectAsync(dev.Id);
        telemetry.IsMqttConnected.ShouldBeTrue();
        telemetry.IsPrinterOnline.ShouldBeTrue();
        telemetry.LastReportAtUtc.ShouldNotBeNull();
        telemetry.DetectedModel.ShouldBe("P1S");
        telemetry.ProgressPercent.ShouldBe(55);

        await _runtimeAppService.SetChamberLightAsync(dev.Id, new SetChamberLightInput { TurnOn = true });
        await _runtimeAppService.SetPrintSpeedAsync(dev.Id, new SetPrintSpeedInput { SpeedLevel = (int)PrintSpeedEnum.Sport });
        await _runtimeAppService.SkipObjectsAsync(dev.Id, new SkipObjectsInput { ObjectIds = new List<int> { 4, 8 } });
        await _runtimeAppService.SetTemperatureAsync(dev.Id, new SetTemperatureInput { Target = "Bed", Temperature = 65 });

        var files = await _runtimeAppService.GetFtpFilesAsync(dev.Id, "/");
        files.Count.ShouldBe(1);
        files[0].Name.ShouldBe("benchy.3mf");

        var snapshotStream = await _runtimeAppService.GetCameraSnapshotAsync(dev.Id);
        snapshotStream.ContentType.ShouldBe("image/jpeg");

        var fakeFactory = (FakeBambuPrinterClientFactory)GetRequiredService<IBambuPrinterClientFactory>();
        fakeFactory.LastCreatedPrinter.ExecutedActions.ShouldContain("Light:True");
        fakeFactory.LastCreatedPrinter.ExecutedActions.ShouldContain("Speed:Sport");
        fakeFactory.LastCreatedPrinter.ExecutedActions.ShouldContain("Skip:4,8");
        fakeFactory.LastCreatedPrinter.ExecutedActions.ShouldContain("BedTemp:65");

        await fakeFactory.LastCreatedPrinter.TriggerFinishEventAsync();
        receivedFinishEto.ShouldNotBeNull();
        receivedFinishEto!.DeviceId.ShouldBe(dev.Id);
        receivedFinishEto.IsSucceeded.ShouldBeTrue();

        // Simulate printer powered off while MQTT broker remains connected
        await fakeFactory.LastCreatedPrinter.SetSimulatedOnlineAsync(false);
        var offlineTelemetry = await _runtimeAppService.GetTelemetryAsync(dev.Id, connectIfIdle: false);
        offlineTelemetry.IsMqttConnected.ShouldBeTrue();
        offlineTelemetry.IsPrinterOnline.ShouldBeFalse();

        var deviceDto = await _deviceAppService.GetAsync(dev.Id);
        deviceDto.IsMqttConnected.ShouldBeTrue();
        deviceDto.IsPrinterOnline.ShouldBeFalse();
        deviceDto.SupportsDualExtruder.ShouldBeFalse();

        // Dual-extruder models (H2C / X2D) expose both Right (NozzleTemp / T0) and Left (LeftNozzleTemp / T1) hotends
        var h2c = await _deviceAppService.CreateLanDeviceAsync(new CreateLanDeviceDto
        {
            Serial = "31B00A11223344",
            Name = "Dual H2C",
            ModelName = "O1C",
            ProductName = "H2C",
            IpAddress = "192.168.1.190",
            AccessCode = "87654321",
            AutoConnect = false
        });
        h2c.SupportsDualExtruder.ShouldBeTrue();

        var h2cTelemetry = await _runtimeAppService.ConnectAsync(h2c.Id);
        h2cTelemetry.DetectedModel.ShouldBe("H2C");
        h2cTelemetry.SupportsDualExtruder.ShouldBeTrue();
        h2cTelemetry.ActiveExtruderIndex.ShouldBe(1);
        h2cTelemetry.NozzleTemp.ShouldBe(215.5f);
        h2cTelemetry.NozzleTargetTemp.ShouldBe(220f);
        h2cTelemetry.LeftNozzleTemp.ShouldBe(240.5f);
        h2cTelemetry.LeftNozzleTargetTemp.ShouldBe(245f);
        h2cTelemetry.LeftNozzleDiameter.ShouldBe(0.2f);
        h2cTelemetry.LeftNozzleType.ShouldBe("StainlessSteel");

        await _runtimeAppService.SetTemperatureAsync(h2c.Id, new SetTemperatureInput { Target = "RightNozzle", Temperature = 210 });
        await _runtimeAppService.SetTemperatureAsync(h2c.Id, new SetTemperatureInput { Target = "LeftNozzle", Temperature = 250 });
        fakeFactory.LastCreatedPrinter.ExecutedActions.ShouldContain("NozzleTemp:T0:210");
        fakeFactory.LastCreatedPrinter.ExecutedActions.ShouldContain("NozzleTemp:T1:250");

        var enrichedH2c = await _deviceAppService.GetAsync(h2c.Id);
        enrichedH2c.SupportsDualExtruder.ShouldBeTrue();
        enrichedH2c.NozzleTemperature.ShouldBe(215.5f);
        enrichedH2c.LeftNozzleTemperature.ShouldBe(240.5f);

        var x2d = await _deviceAppService.CreateLanDeviceAsync(new CreateLanDeviceDto
        {
            Serial = "20P00A11223344",
            Name = "Dual X2D",
            ModelName = "O2D",
            ProductName = "X2D",
            IpAddress = "192.168.1.191",
            AccessCode = "87654321",
            AutoConnect = false
        });
        x2d.SupportsDualExtruder.ShouldBeTrue();
    }

    [Fact]
    public async Task BambuCloudHttpLoggingHandler_LogsRequestsAndResponses_WithSecretsRedacted()
    {
        var logSink = GetRequiredService<CapturedBambuHttpLogSink>();
        logSink.Clear();

        var bound = await _accountAppService.BindAsync(new CreateBambuLabAccountDto
        {
            Account = "audit-log@bambulab.cn",
            CloudType = BambuLabCloudTypeEnum.China,
            LoginMethod = BambuAccountLoginMethod.Password,
            Password = "UltraSecretPassword#2026"
        });
        bound.Status.ShouldBe(AccountBindResultStatus.Succeeded);

        var cloudDevices = await _deviceAppService.GetCloudDevicesAsync(bound.Account!.Id);
        cloudDevices.Count.ShouldBe(1);

        // Verify slicer settings stream reading also works intact after response buffering/logging
        var cloudFactory = GetRequiredService<IBambuCloudClientFactory>();
        using (var cloud = cloudFactory.Create(BambuLabCloudTypeEnum.China))
        {
            await cloud.LoginWithTokenAsync("stream-test-access-token-1234567890", "stream-test-refresh-token-1234567890");
            using var slicerDoc = await cloud.GetSlicerSettingsAsync();
            slicerDoc.RootElement.TryGetProperty("hits", out _).ShouldBeTrue();
        }

        var logs = logSink.Entries.ToArray();
        logs.Length.ShouldBeGreaterThanOrEqualTo(6);

        var joinedLogs = string.Join("\n", System.Linq.Enumerable.Select(logs, x => x.Message));
        joinedLogs.ShouldContain("[BambuCloud HTTP >>] POST https://api.bambulab.cn/v1/user-service/user/login");
        joinedLogs.ShouldContain("[BambuCloud HTTP <<] 200 OK");
        joinedLogs.ShouldContain("[BambuCloud HTTP >>] GET https://api.bambulab.cn/v1/iot-service/api/user/bind");
        joinedLogs.ShouldContain("audit-log@bambulab.cn");
        joinedLogs.ShouldContain("00M09A35018888");

        // None of the raw secrets may appear anywhere in logged messages
        joinedLogs.ShouldNotContain("UltraSecretPassword#2026");
        joinedLogs.ShouldNotContain("fake-cloud-access-token");
        joinedLogs.ShouldNotContain("fake-refresh-token");
        joinedLogs.ShouldNotContain("13572468"); // dev_access_code from /user/bind
        joinedLogs.ShouldNotContain("stream-test-access-token-1234567890");
        joinedLogs.ShouldNotContain("stream-test-refresh-token-1234567890");
        joinedLogs.ShouldContain("Bearer fake****oken");
    }

    [Fact]
    public async Task PrinterNotifications_SupportsMultipleProvidersPerState_CustomVsFixedContent_Concurrency_And_RuntimeDeduplication()
    {
        // Verify built-in ConsoleNotificationProvider itself is registered in DI as IBambuNotificationProvider by BambuLabPrinterApplicationModule
        var registeredProviders = GetRequiredService<IEnumerable<IBambuNotificationProvider>>().ToList();
        registeredProviders.ShouldContain(p => p.GetType() == typeof(ConsoleNotificationProvider));

        var notifySink = GetRequiredService<CapturedPrinterNotificationSink>();
        notifySink.Clear();

        var dev = await _deviceAppService.CreateLanDeviceAsync(new CreateLanDeviceDto
        {
            Serial = "31B00A99887766",
            Name = "Studio H2C",
            ModelName = "O1C",
            ProductName = "H2C",
            IpAddress = "192.168.1.188",
            AccessCode = "24681357",
            AutoConnect = false
        });

        var initialSettings = await _deviceAppService.GetNotificationSettingsAsync(dev.Id);
        initialSettings.AutoConnect.ShouldBeFalse();
        initialSettings.AvailableProviders.ShouldContain(p => p.Name == "Console" && p.SupportsCustomContent);
        initialSettings.AvailableProviders.ShouldContain(p => p.Name == "FixedBuzz" && !p.SupportsCustomContent);
        initialSettings.AvailableStates.Count.ShouldBe(10);
        initialSettings.AvailableStates.ShouldContain(s => s.State == PrinterNotificationTriggerState.PrintProgress);

        var staleStamp = initialSettings.ConcurrencyStamp;

        // Bind TWO providers to Pause (one custom template, one fixed-content provider with parameter), plus Offline and HmsFault
        var saved = await _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
        {
            EnableAutoConnect = true,
            ConcurrencyStamp = initialSettings.ConcurrencyStamp,
            Rules = new List<UpsertDeviceNotificationRuleDto>
            {
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.Pause,
                    ProviderName = "Console",
                    IsEnabled = true,
                    CustomTemplate = "PAUSED {DeviceName} ({Serial}) job={FileName} pct={Progress} stage={Stage}"
                },
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.Pause,
                    ProviderName = "FixedBuzz",
                    IsEnabled = true,
                    CustomTemplate = "THIS MUST BE STRIPPED BECAUSE SupportsCustomContent=false",
                    Parameters = new Dictionary<string, string> { ["TargetRoom"] = "Lab-A" }
                },
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.Offline,
                    ProviderName = "Console",
                    IsEnabled = true,
                    CustomTemplate = null // Uses default localized template
                },
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.HmsFault,
                    ProviderName = "Console",
                    IsEnabled = true,
                    CustomTemplate = "HMS {DeviceName}: {Faults}"
                }
            }
        });

        saved.ConcurrencyStamp.ShouldNotBe(staleStamp);
        saved.AutoConnect.ShouldBeTrue();
        saved.Rules.Count.ShouldBe(4);
        saved.Rules.Single(r => r.ProviderName == "FixedBuzz").CustomTemplate.ShouldBeNull();
        saved.Rules.Single(r => r.ProviderName == "FixedBuzz").Parameters["TargetRoom"].ShouldBe("Lab-A");

        // Stale ConcurrencyStamp must throw AbpDbConcurrencyException
        await Should.ThrowAsync<AbpDbConcurrencyException>(() =>
            _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
            {
                ConcurrencyStamp = staleStamp,
                Rules = new List<UpsertDeviceNotificationRuleDto>()
            }));

        var reloadedDev = await _deviceAppService.GetAsync(dev.Id);
        reloadedDev.EnabledNotificationCount.ShouldBe(4);
        reloadedDev.AutoConnect.ShouldBeTrue();

        // 1. Initial Connect must NOT misfire baseline Running / Online notifications
        await _runtimeAppService.ConnectAsync(dev.Id);
        notifySink.Entries.Count.ShouldBe(0);

        var fakeFactory = (FakeBambuPrinterClientFactory)GetRequiredService<IBambuPrinterClientFactory>();
        var fakePrinter = fakeFactory.LastCreatedPrinter;

        // 2. Intra-state stage update (still RUNNING) must NOT fire notifications
        await fakePrinter.TriggerStatusTransitionAsync(PrintStatusEnum.CHANGING_FILAMENT, GcodeStateEnum.RUNNING);
        notifySink.Entries.Count.ShouldBe(0);

        // 3. Transition RUNNING -> PAUSE triggers BOTH Console (with rendered template) and FixedBuzz (RenderedContent == null)
        await fakePrinter.TriggerStatusTransitionAsync(PrintStatusEnum.PAUSED_FILAMENT_RUNOUT, GcodeStateEnum.PAUSE);
        var pauseDeliveries = notifySink.Entries.ToArray();
        pauseDeliveries.Length.ShouldBe(2);

        var consolePause = pauseDeliveries.Single(x => x.ProviderName == "Console");
        consolePause.Context.RenderedContent.ShouldBe("PAUSED Studio H2C (31B00A99887766) job=Benchy pct=55% stage=PAUSED_FILAMENT_RUNOUT");
        consolePause.ConsoleLine.ShouldNotBeNull();
        consolePause.ConsoleLine!.ShouldContain("[BambuLab Notification]");
        consolePause.ConsoleLine.ShouldContain("PAUSED Studio H2C");

        var buzzPause = pauseDeliveries.Single(x => x.ProviderName == "FixedBuzz");
        buzzPause.Context.RenderedContent.ShouldBeNull();
        buzzPause.Context.Parameters["TargetRoom"].ShouldBe("Lab-A");

        notifySink.Clear();

        // 4. Offline transition fires once (with default localized template); duplicate offline report is suppressed
        await fakePrinter.SetSimulatedOnlineAsync(false);
        await fakePrinter.SetSimulatedOnlineAsync(false);
        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryPeek(out var offlineEntry).ShouldBeTrue();
        offlineEntry.Context.TriggerState.ShouldBe(PrinterNotificationTriggerState.Offline);
        offlineEntry.Context.RenderedContent.ShouldNotBeNullOrWhiteSpace();
        offlineEntry.Context.RenderedContent!.ShouldContain("Studio H2C");

        notifySink.Clear();

        // 5. HMS fault fires once per newly detected code; repeating identical HMS list does not spam
        var fault1 = new HmsErrorEntry(1, 2, "HMS_0700_0100_0001_0001", 7, 2);
        await fakePrinter.TriggerHmsErrorsAsync(new[] { fault1 });
        await fakePrinter.TriggerHmsErrorsAsync(new[] { fault1 });
        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryDequeue(out var hmsDelivery).ShouldBeTrue();
        hmsDelivery.Context.RenderedContent.ShouldBe("HMS Studio H2C: HMS_0700_0100_0001_0001");

        // Clearing faults and triggering again should notify again
        await fakePrinter.TriggerHmsErrorsAsync(Array.Empty<HmsErrorEntry>());
        await fakePrinter.TriggerHmsErrorsAsync(new[] { fault1 });
        notifySink.Entries.Count.ShouldBe(1);

        notifySink.Clear();

        // 6. Test notification endpoint dispatches immediately with IsTest = true
        await _deviceAppService.SendTestNotificationAsync(dev.Id, new SendTestDeviceNotificationDto
        {
            TriggerState = PrinterNotificationTriggerState.Finish,
            ProviderName = "Console",
            CustomTemplate = "TEST {DeviceName} finished {FileName}"
        });
        notifySink.Entries.TryDequeue(out var testDelivery).ShouldBeTrue();
        testDelivery.Context.IsTest.ShouldBeTrue();
        testDelivery.ConsoleLine!.ShouldContain("[BambuLab Notification TEST]");
        testDelivery.Context.RenderedContent.ShouldBe("TEST Studio H2C finished Benchy");

        // 7. Second update modifies existing Pause/Console template, removes Offline/HmsFault/FixedBuzz, and adds Finish/Console
        var latestSettings = await _deviceAppService.GetNotificationSettingsAsync(dev.Id);
        var updatedAgain = await _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
        {
            ConcurrencyStamp = latestSettings.ConcurrencyStamp,
            Rules = new List<UpsertDeviceNotificationRuleDto>
            {
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.Pause,
                    ProviderName = "Console",
                    IsEnabled = true,
                    CustomTemplate = "UPDATED PAUSE {DeviceName}"
                },
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.Finish,
                    ProviderName = "Console",
                    IsEnabled = true,
                    CustomTemplate = "DONE {DeviceName}"
                }
            }
        });
        updatedAgain.Rules.Count.ShouldBe(2);

        var reloadedSettings = await _deviceAppService.GetNotificationSettingsAsync(dev.Id);
        reloadedSettings.Rules.Count.ShouldBe(2);
        reloadedSettings.Rules.Single(r => r.TriggerState == PrinterNotificationTriggerState.Pause).CustomTemplate.ShouldBe("UPDATED PAUSE {DeviceName}");
        reloadedSettings.Rules.Single(r => r.TriggerState == PrinterNotificationTriggerState.Finish).CustomTemplate.ShouldBe("DONE {DeviceName}");
    }

    [Fact]
    public async Task PrinterNotifications_Persists_CultureName_And_Dispatches_Using_RuleCulture()
    {
        var notifySink = GetRequiredService<CapturedPrinterNotificationSink>();
        notifySink.Clear();

        var dev = await _deviceAppService.CreateLanDeviceAsync(new CreateLanDeviceDto
        {
            Serial = "01P00A39188811",
            Name = "Culture P1S",
            ModelName = "C12",
            ProductName = "P1S",
            IpAddress = "192.168.1.181",
            AccessCode = "11223344",
            AutoConnect = false
        });

        var initial = await _deviceAppService.GetNotificationSettingsAsync(dev.Id);

        // Save rule under English UI culture
        DeviceNotificationSettingsDto savedEn;
        using (CultureHelper.Use("en", "en"))
        {
            savedEn = await _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
            {
                ConcurrencyStamp = initial.ConcurrencyStamp,
                Rules = new List<UpsertDeviceNotificationRuleDto>
                {
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.Offline,
                        ProviderName = "Console",
                        IsEnabled = true,
                        CustomTemplate = null
                    }
                }
            });
        }

        savedEn.Rules.Single().CultureName.ShouldBe("en");
        savedEn.Rules.Single().CustomTemplate.ShouldBeNull();

        var handler = GetRequiredService<PrinterNotificationEventHandler>();
        var eto = new PrinterOnlineStateChangedEto
        {
            DeviceId = dev.Id,
            TenantId = null,
            OwnerId = BambuLabPrinterTestConsts.UserAId,
            Serial = dev.Serial,
            DeviceName = dev.Name,
            IsOnline = false,
            OccurredAtUtc = new DateTime(2026, 12, 21, 5, 0, 0, DateTimeKind.Utc)
        };

        // Even when ambient culture is zh-Hans, rule saved under "en" must dispatch in English
        using (CultureHelper.Use("zh-Hans", "zh-Hans"))
        {
            await handler.HandleEventAsync(eto);
        }

        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryDequeue(out var enDelivery).ShouldBeTrue();
        enDelivery.Context.CultureName.ShouldBe("en");
        enDelivery.Context.TriggerStateDisplayName.ShouldBe("Printer Offline / Powered Off (Offline)");
        enDelivery.Context.RenderedContent.ShouldNotBeNull();
        enDelivery.Context.RenderedContent!.ShouldContain("went offline or powered off");

        // Re-save under zh-Hans (including Idle default template that uses {PreviousState}) -> CultureName updates to zh-Hans
        DeviceNotificationSettingsDto savedZh;
        using (CultureHelper.Use("zh-Hans", "zh-Hans"))
        {
            savedZh = await _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
            {
                ConcurrencyStamp = savedEn.ConcurrencyStamp,
                Rules = new List<UpsertDeviceNotificationRuleDto>
                {
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.Offline,
                        ProviderName = "Console",
                        IsEnabled = true,
                        CustomTemplate = null
                    },
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.Idle,
                        ProviderName = "Console",
                        IsEnabled = true,
                        CustomTemplate = null
                    }
                }
            });
        }

        savedZh.Rules.ShouldAllBe(r => r.CultureName == "zh-Hans");

        // Even when ambient culture is en, rule saved under "zh-Hans" must dispatch in Chinese,
        // and {PreviousState} in default Idle template must also localize to Chinese!
        using (CultureHelper.Use("en", "en"))
        {
            await handler.HandleEventAsync(eto);
            await handler.HandleEventAsync(new PrinterStatusChangedEto
            {
                DeviceId = dev.Id,
                TenantId = null,
                OwnerId = BambuLabPrinterTestConsts.UserAId,
                Serial = dev.Serial,
                DeviceName = dev.Name,
                PreviousGcodeState = nameof(GcodeStateEnum.FINISH),
                CurrentGcodeState = nameof(GcodeStateEnum.IDLE),
                CurrentStage = nameof(PrintStatusEnum.IDLE),
                OccurredAtUtc = new DateTime(2026, 12, 21, 5, 5, 0, DateTimeKind.Utc)
            });
        }

        notifySink.Entries.Count.ShouldBe(2);
        notifySink.Entries.TryDequeue(out var zhDelivery).ShouldBeTrue();
        zhDelivery.Context.CultureName.ShouldBe("zh-Hans");
        zhDelivery.Context.TriggerStateDisplayName.ShouldBe("打印机离线/关机 (Offline)");
        zhDelivery.Context.RenderedContent.ShouldNotBeNull();
        zhDelivery.Context.RenderedContent!.ShouldContain("已离线或关机");

        notifySink.Entries.TryDequeue(out var zhIdleDelivery).ShouldBeTrue();
        zhIdleDelivery.Context.CultureName.ShouldBe("zh-Hans");
        zhIdleDelivery.Context.RenderedContent.ShouldNotBeNull();
        zhIdleDelivery.Context.RenderedContent!.ShouldContain("上一状态：打印完成 (FINISH)");

        // Admin (ManageAll) editing User A's device under English UI without explicit CultureName
        // must preserve User A's existing zh-Hans culture rather than overwriting it with "en"
        DeviceNotificationSettingsDto adminSaved;
        using (_principalAccessor.Change(BambuLabPrinterTestConsts.CreatePrincipal(BambuLabPrinterTestConsts.AdminUserId, "fleetAdmin", manageAll: true)))
        using (CultureHelper.Use("en", "en"))
        {
            adminSaved = await _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
            {
                ConcurrencyStamp = savedZh.ConcurrencyStamp,
                Rules = new List<UpsertDeviceNotificationRuleDto>
                {
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.Offline,
                        ProviderName = "Console",
                        IsEnabled = true,
                        CustomTemplate = "{DeviceName}: {PreviousState} -> {CurrentState}"
                    },
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.Finish,
                        ProviderName = "Console",
                        IsEnabled = true,
                        CustomTemplate = null
                    }
                }
            });
        }

        adminSaved.Rules.ShouldAllBe(r => r.CultureName == "zh-Hans");

        using (CultureHelper.Use("en", "en"))
        {
            await handler.HandleEventAsync(eto);
        }

        notifySink.Entries.TryDequeue(out var adminPreservedDelivery).ShouldBeTrue();
        adminPreservedDelivery.Context.CultureName.ShouldBe("zh-Hans");
        adminPreservedDelivery.Context.RenderedContent.ShouldBe("Culture P1S: 打印机上线 (Online) -> 打印机离线/关机 (Offline)");

        // Explicit CultureName on UpsertDeviceNotificationRuleDto overrides ambient culture,
        // while an invalid explicit CultureName is rejected by DTO validation
        DeviceNotificationSettingsDto explicitCultureSaved;
        using (CultureHelper.Use("zh-Hans", "zh-Hans"))
        {
            await Should.ThrowAsync<AbpValidationException>(() =>
                _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
                {
                    ConcurrencyStamp = adminSaved.ConcurrencyStamp,
                    Rules = new List<UpsertDeviceNotificationRuleDto>
                    {
                        new()
                        {
                            TriggerState = PrinterNotificationTriggerState.Offline,
                            ProviderName = "Console",
                            IsEnabled = true,
                            CultureName = "invalid_culture_$$$"
                        }
                    }
                }));

            explicitCultureSaved = await _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
            {
                ConcurrencyStamp = adminSaved.ConcurrencyStamp,
                Rules = new List<UpsertDeviceNotificationRuleDto>
                {
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.Offline,
                        ProviderName = "Console",
                        IsEnabled = true,
                        CultureName = "en"
                    }
                }
            });

            await _deviceAppService.SendTestNotificationAsync(dev.Id, new SendTestDeviceNotificationDto
            {
                TriggerState = PrinterNotificationTriggerState.Finish,
                ProviderName = "Console"
            });
        }

        explicitCultureSaved.Rules.Single().CultureName.ShouldBe("en");
        notifySink.Entries.TryDequeue(out var testCultureDelivery).ShouldBeTrue();
        testCultureDelivery.Context.IsTest.ShouldBeTrue();
        testCultureDelivery.Context.CultureName.ShouldBe("zh-Hans");

        // Invalid persisted CultureName should gracefully fall back without throwing
        var deviceRepository = GetRequiredService<IDeviceRepository>();
        await WithUnitOfWorkAsync(async () =>
        {
            var entity = await deviceRepository.GetAsync(dev.Id, includeDetails: true);
            entity.SetNotificationRules(
                new[]
                {
                    new DeviceNotificationRuleSpec(
                        PrinterNotificationTriggerState.Offline,
                        "Console",
                        true,
                        null,
                        null,
                        "invalid_culture_$$$")
                },
                () => Guid.NewGuid());
            await deviceRepository.UpdateAsync(entity, autoSave: true);
        });

        using (CultureHelper.Use("en", "en"))
        {
            await handler.HandleEventAsync(eto);
        }

        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryDequeue(out var fallbackDelivery).ShouldBeTrue();
        fallbackDelivery.Context.RenderedContent.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task PrinterNotifications_Enforces_PerProvider_ScheduleCron_TimeZone_And_AllDay_Default()
    {
        var notifySink = GetRequiredService<CapturedPrinterNotificationSink>();
        notifySink.Clear();

        var dev = await _deviceAppService.CreateLanDeviceAsync(new CreateLanDeviceDto
        {
            Serial = "01P00A39188822",
            Name = "Schedule P1S",
            ModelName = "C12",
            ProductName = "P1S",
            IpAddress = "192.168.1.182",
            AccessCode = "22334455",
            AutoConnect = false
        });

        var initial = await _deviceAppService.GetNotificationSettingsAsync(dev.Id);
        initial.ServerTimeZoneId.ShouldNotBeNullOrWhiteSpace();

        // 1. DTO validation rejects malformed Cron or invalid TimeZoneId
        await Should.ThrowAsync<AbpValidationException>(() =>
            _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
            {
                ConcurrencyStamp = initial.ConcurrencyStamp,
                Rules = new List<UpsertDeviceNotificationRuleDto>
                {
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.Finish,
                        ProviderName = "Console",
                        IsEnabled = true,
                        ActiveScheduleCron = "invalid cron",
                        TimeZoneId = "Asia/Shanghai"
                    }
                }
            }));

        await Should.ThrowAsync<AbpValidationException>(() =>
            _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
            {
                ConcurrencyStamp = initial.ConcurrencyStamp,
                Rules = new List<UpsertDeviceNotificationRuleDto>
                {
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.Finish,
                        ProviderName = "Console",
                        IsEnabled = true,
                        ActiveScheduleCron = "* 8-21 * * *",
                        TimeZoneId = "Invalid/Timezone_999"
                    }
                }
            }));

        // 2. Save multi-clause daily window Cron (08:30-22:15 in Asia/Shanghai) on Console,
        // custom weekday overnight Cron (* 22-23,0-7 * * 1-5 in Asia/Shanghai) on FixedBuzz,
        // and all-day default on HmsFault
        NotificationScheduleCronHelper.TryBuildDailyWindowCron("08:30", "22:15", out var dayWindowCron).ShouldBeTrue();

        var saved = await _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
        {
            ConcurrencyStamp = initial.ConcurrencyStamp,
            Rules = new List<UpsertDeviceNotificationRuleDto>
            {
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.Finish,
                    ProviderName = "Console",
                    IsEnabled = true,
                    ActiveScheduleCron = dayWindowCron,
                    TimeZoneId = "Asia/Shanghai",
                    CustomTemplate = "DAYTIME {DeviceName} DONE AT {Time}"
                },
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.Finish,
                    ProviderName = "FixedBuzz",
                    IsEnabled = true,
                    ActiveScheduleCron = "* 22-23,0-7 * * 1-5",
                    TimeZoneId = "Asia/Shanghai"
                },
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.HmsFault,
                    ProviderName = "Console",
                    IsEnabled = true,
                    CustomTemplate = "ALLDAY HMS {DeviceName}"
                }
            }
        });

        var consoleFinishRule = saved.Rules.Single(r => r.TriggerState == PrinterNotificationTriggerState.Finish && r.ProviderName == "Console");
        consoleFinishRule.ActiveScheduleCron.ShouldBe("30-59 8 * * *; * 9-21 * * *; 0-14 22 * * *");
        consoleFinishRule.TimeZoneId.ShouldBe("Asia/Shanghai");

        var buzzFinishRule = saved.Rules.Single(r => r.TriggerState == PrinterNotificationTriggerState.Finish && r.ProviderName == "FixedBuzz");
        buzzFinishRule.ActiveScheduleCron.ShouldBe("* 22-23,0-7 * * 1-5");
        buzzFinishRule.TimeZoneId.ShouldBe("Asia/Shanghai");

        var hmsAllDayRule = saved.Rules.Single(r => r.TriggerState == PrinterNotificationTriggerState.HmsFault);
        hmsAllDayRule.ActiveScheduleCron.ShouldBeNull();
        hmsAllDayRule.TimeZoneId.ShouldBeNull();

        var handler = GetRequiredService<PrinterNotificationEventHandler>();

        // 3. Friday 2026-12-25 02:30:00 UTC == Friday 10:30:00 Asia/Shanghai (UTC+8)
        // -> matches Console (08:30-22:15 Asia/Shanghai), skips FixedBuzz
        await handler.HandleEventAsync(new PrinterStatusChangedEto
        {
            DeviceId = dev.Id,
            TenantId = null,
            OwnerId = BambuLabPrinterTestConsts.UserAId,
            Serial = dev.Serial,
            DeviceName = dev.Name,
            PreviousGcodeState = nameof(GcodeStateEnum.RUNNING),
            CurrentGcodeState = nameof(GcodeStateEnum.FINISH),
            CurrentStage = nameof(PrintStatusEnum.IDLE),
            FileName = "day_job.3mf",
            ProgressPercent = 100,
            OccurredAtUtc = new DateTime(2026, 12, 25, 2, 30, 0, DateTimeKind.Utc)
        });

        var dayDeliveries = notifySink.Entries.ToArray();
        dayDeliveries.Length.ShouldBe(1);
        dayDeliveries[0].ProviderName.ShouldBe("Console");
        dayDeliveries[0].Context.RenderedContent.ShouldBe("DAYTIME Schedule P1S DONE AT 2026-12-25 10:30:00");
        notifySink.Clear();

        // 4. Friday 2026-12-25 15:30:00 UTC == Friday 23:30:00 Asia/Shanghai (weekday 5)
        // -> matches FixedBuzz (* 22-23,0-7 * * 1-5), skips Console
        await handler.HandleEventAsync(new PrinterStatusChangedEto
        {
            DeviceId = dev.Id,
            TenantId = null,
            OwnerId = BambuLabPrinterTestConsts.UserAId,
            Serial = dev.Serial,
            DeviceName = dev.Name,
            PreviousGcodeState = nameof(GcodeStateEnum.RUNNING),
            CurrentGcodeState = nameof(GcodeStateEnum.FINISH),
            CurrentStage = nameof(PrintStatusEnum.IDLE),
            FileName = "night_job.3mf",
            ProgressPercent = 100,
            OccurredAtUtc = new DateTime(2026, 12, 25, 15, 30, 0, DateTimeKind.Utc)
        });

        var nightDeliveries = notifySink.Entries.ToArray();
        nightDeliveries.Length.ShouldBe(1);
        nightDeliveries[0].ProviderName.ShouldBe("FixedBuzz");
        notifySink.Clear();

        // 5. Friday 2026-12-25 18:15:00 UTC == Saturday 2026-12-26 02:15:00 Asia/Shanghai (Saturday = 6, outside 1-5!)
        // -> neither Finish rule matches, while all-day HmsFault Console dispatches
        await handler.HandleEventAsync(new PrinterStatusChangedEto
        {
            DeviceId = dev.Id,
            TenantId = null,
            OwnerId = BambuLabPrinterTestConsts.UserAId,
            Serial = dev.Serial,
            DeviceName = dev.Name,
            PreviousGcodeState = nameof(GcodeStateEnum.RUNNING),
            CurrentGcodeState = nameof(GcodeStateEnum.FINISH),
            CurrentStage = nameof(PrintStatusEnum.IDLE),
            FileName = "sat_dawn_job.3mf",
            ProgressPercent = 100,
            OccurredAtUtc = new DateTime(2026, 12, 25, 18, 15, 0, DateTimeKind.Utc)
        });
        await handler.HandleEventAsync(new PrinterHmsFaultEto
        {
            DeviceId = dev.Id,
            TenantId = null,
            OwnerId = BambuLabPrinterTestConsts.UserAId,
            Serial = dev.Serial,
            DeviceName = dev.Name,
            FaultCodes = new List<string> { "HMS_0700_0100_0001_0001" },
            OccurredAtUtc = new DateTime(2026, 12, 25, 18, 15, 0, DateTimeKind.Utc)
        });

        var satDawnDeliveries = notifySink.Entries.ToArray();
        satDawnDeliveries.Length.ShouldBe(1);
        satDawnDeliveries[0].ProviderName.ShouldBe("Console");
        satDawnDeliveries[0].Context.TriggerState.ShouldBe(PrinterNotificationTriggerState.HmsFault);
        notifySink.Clear();

        // 6. Resetting Console Finish rule back to All-Day (null) clears ActiveScheduleCron & TimeZoneId and restores 24h delivery
        var resetToAllDay = await _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
        {
            ConcurrencyStamp = saved.ConcurrencyStamp,
            Rules = new List<UpsertDeviceNotificationRuleDto>
            {
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.Finish,
                    ProviderName = "Console",
                    IsEnabled = true,
                    ActiveScheduleCron = null,
                    TimeZoneId = null,
                    CustomTemplate = "ALLDAY {DeviceName} DONE"
                }
            }
        });

        resetToAllDay.Rules.Single().ActiveScheduleCron.ShouldBeNull();
        resetToAllDay.Rules.Single().TimeZoneId.ShouldBeNull();

        await handler.HandleEventAsync(new PrinterStatusChangedEto
        {
            DeviceId = dev.Id,
            TenantId = null,
            OwnerId = BambuLabPrinterTestConsts.UserAId,
            Serial = dev.Serial,
            DeviceName = dev.Name,
            PreviousGcodeState = nameof(GcodeStateEnum.RUNNING),
            CurrentGcodeState = nameof(GcodeStateEnum.FINISH),
            CurrentStage = nameof(PrintStatusEnum.IDLE),
            OccurredAtUtc = new DateTime(2026, 12, 25, 15, 30, 0, DateTimeKind.Utc)
        });

        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryDequeue(out var restoredDelivery).ShouldBeTrue();
        restoredDelivery.ProviderName.ShouldBe("Console");
        restoredDelivery.Context.RenderedContent.ShouldBe("ALLDAY Schedule P1S DONE");
    }

    [Fact]
    public async Task GlobalLedAutoTurnOffSetting_ValidatesAndAuthorizes_TurnsOffAfterDelayOnFinishOrFailed_And_CancelsOnNewJobOrDisable()
    {
        var settingsService = GetRequiredService<IBambuLabPrinterSettingsAppService>();
        var ledScheduler = GetRequiredService<IPrinterLedAutoOffScheduler>();
        var timeProvider = GetRequiredService<ManualTestTimeProvider>();
        var fakeFactory = (FakeBambuPrinterClientFactory)GetRequiredService<IBambuPrinterClientFactory>();

        // 1. Default values & authorization / validation checks
        var defaults = await settingsService.GetAsync();
        defaults.AutoTurnOffLedAfterFinish.ShouldBeFalse();
        defaults.AutoTurnOffLedDelayMinutes.ShouldBe(BambuLabPrinterSettingConsts.DefaultAutoTurnOffLedDelayMinutes);

        using (_principalAccessor.Change(BambuLabPrinterTestConsts.CreatePrincipal(BambuLabPrinterTestConsts.UserBId, "userNoSettingsPerm", denySettings: true)))
        {
            await Should.ThrowAsync<AbpAuthorizationException>(() => settingsService.GetAsync());
            await Should.ThrowAsync<AbpAuthorizationException>(() =>
                settingsService.UpdateAsync(new UpdateBambuLabPrinterSettingsDto
                {
                    AutoTurnOffLedAfterFinish = true,
                    AutoTurnOffLedDelayMinutes = 5
                }));
        }

        await Should.ThrowAsync<AbpValidationException>(() =>
            settingsService.UpdateAsync(new UpdateBambuLabPrinterSettingsDto
            {
                AutoTurnOffLedAfterFinish = true,
                AutoTurnOffLedDelayMinutes = -1
            }));

        await Should.ThrowAsync<AbpValidationException>(() =>
            settingsService.UpdateAsync(new UpdateBambuLabPrinterSettingsDto
            {
                AutoTurnOffLedAfterFinish = true,
                AutoTurnOffLedDelayMinutes = 1441
            }));

        // 2. Connect a printer; while setting is disabled, FINISH must NOT turn off chamber LED
        var dev = await _deviceAppService.CreateLanDeviceAsync(new CreateLanDeviceDto
        {
            Serial = "01P00A39186600",
            Name = "Night Print P1S",
            ModelName = "C12",
            ProductName = "P1S",
            IpAddress = "192.168.1.166",
            AccessCode = "66778899",
            AutoConnect = true
        });

        await _runtimeAppService.ConnectAsync(dev.Id);
        var fakePrinter = fakeFactory.LastCreatedPrinter;
        fakePrinter.ExecutedActions.Clear();

        await fakePrinter.TriggerFinishEventAsync();
        ledScheduler.HasPendingTurnOff(null, dev.Id).ShouldBeFalse();
        fakePrinter.ExecutedActions.ShouldNotContain("Light:False");

        // 3. Enable global setting with 10-minute delay -> FINISH schedules turn-off and fires at 10 minutes
        await settingsService.UpdateAsync(new UpdateBambuLabPrinterSettingsDto
        {
            AutoTurnOffLedAfterFinish = true,
            AutoTurnOffLedDelayMinutes = 10
        });

        var updatedSettings = await settingsService.GetAsync();
        updatedSettings.AutoTurnOffLedAfterFinish.ShouldBeTrue();
        updatedSettings.AutoTurnOffLedDelayMinutes.ShouldBe(10);

        await fakePrinter.TriggerFinishEventAsync();
        ledScheduler.HasPendingTurnOff(null, dev.Id).ShouldBeTrue();
        fakePrinter.ExecutedActions.ShouldNotContain("Light:False");

        // At 9 minutes: still pending, LED still untouched
        timeProvider.Advance(TimeSpan.FromMinutes(9));
        fakePrinter.ExecutedActions.ShouldNotContain("Light:False");
        ledScheduler.HasPendingTurnOff(null, dev.Id).ShouldBeTrue();

        // At 10 minutes: timer fires and sends Light:False
        timeProvider.Advance(TimeSpan.FromMinutes(1));
        await ledScheduler.WaitForPendingTasksAsync();
        fakePrinter.ExecutedActions.ShouldContain("Light:False");
        ledScheduler.HasPendingTurnOff(null, dev.Id).ShouldBeFalse();

        // 4. FAILED job also triggers delayed chamber LED turn-off
        fakePrinter.ExecutedActions.Clear();
        await fakePrinter.TriggerStatusTransitionAsync(PrintStatusEnum.PRINTING, GcodeStateEnum.RUNNING);
        await fakePrinter.TriggerStatusTransitionAsync(PrintStatusEnum.IDLE, GcodeStateEnum.FAILED);
        ledScheduler.HasPendingTurnOff(null, dev.Id).ShouldBeTrue();

        timeProvider.Advance(TimeSpan.FromMinutes(10));
        await ledScheduler.WaitForPendingTasksAsync();
        fakePrinter.ExecutedActions.ShouldContain("Light:False");

        // 5. Starting a new print job during countdown cancels the pending LED turn-off
        fakePrinter.ExecutedActions.Clear();
        await fakePrinter.TriggerFinishEventAsync();
        ledScheduler.HasPendingTurnOff(null, dev.Id).ShouldBeTrue();

        timeProvider.Advance(TimeSpan.FromMinutes(3));
        await fakePrinter.TriggerStatusTransitionAsync(PrintStatusEnum.HEATBED_PREHEATING, GcodeStateEnum.PREPARE);
        ledScheduler.HasPendingTurnOff(null, dev.Id).ShouldBeFalse();

        timeProvider.Advance(TimeSpan.FromMinutes(15));
        await ledScheduler.WaitForPendingTasksAsync();
        fakePrinter.ExecutedActions.ShouldNotContain("Light:False");

        // 6. Disabling the global setting mid-countdown cancels pending turn-off
        await fakePrinter.TriggerFinishEventAsync();
        ledScheduler.HasPendingTurnOff(null, dev.Id).ShouldBeTrue();

        await settingsService.UpdateAsync(new UpdateBambuLabPrinterSettingsDto
        {
            AutoTurnOffLedAfterFinish = false,
            AutoTurnOffLedDelayMinutes = 10
        });
        ledScheduler.HasPendingTurnOff(null, dev.Id).ShouldBeFalse();

        timeProvider.Advance(TimeSpan.FromMinutes(15));
        fakePrinter.ExecutedActions.ShouldNotContain("Light:False");

        // 7. Delay = 0 minutes turns off chamber LED immediately when job finishes
        await settingsService.UpdateAsync(new UpdateBambuLabPrinterSettingsDto
        {
            AutoTurnOffLedAfterFinish = true,
            AutoTurnOffLedDelayMinutes = 0
        });

        await fakePrinter.TriggerFinishEventAsync();
        fakePrinter.ExecutedActions.ShouldContain("Light:False");
    }

    [Fact]
    public async Task PrinterNotifications_Should_Dispatch_Multiple_PrintProgress_Thresholds_With_Baseline_And_JobReset()
    {
        var notifySink = GetRequiredService<CapturedPrinterNotificationSink>();
        notifySink.Clear();

        var dev = await _deviceAppService.CreateLanDeviceAsync(new CreateLanDeviceDto
        {
            Serial = "01P00A39188899",
            Name = "Progress Milestone P1S",
            ModelName = "C12",
            ProductName = "P1S",
            IpAddress = "192.168.1.189",
            AccessCode = "99887766",
            AutoConnect = true
        });

        var initial = await _deviceAppService.GetNotificationSettingsAsync(dev.Id);
        initial.AvailableStates.ShouldContain(s => s.State == PrinterNotificationTriggerState.PrintProgress);

        // 1. DTO validation rejects missing or out-of-range thresholds for enabled PrintProgress rules
        await Should.ThrowAsync<AbpValidationException>(() =>
            _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
            {
                ConcurrencyStamp = initial.ConcurrencyStamp,
                Rules = new List<UpsertDeviceNotificationRuleDto>
                {
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.PrintProgress,
                        ProviderName = "Console",
                        IsEnabled = true,
                        ProgressThresholds = new List<int>()
                    }
                }
            }));

        await Should.ThrowAsync<AbpValidationException>(() =>
            _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
            {
                ConcurrencyStamp = initial.ConcurrencyStamp,
                Rules = new List<UpsertDeviceNotificationRuleDto>
                {
                    new()
                    {
                        TriggerState = PrinterNotificationTriggerState.PrintProgress,
                        ProviderName = "Console",
                        IsEnabled = true,
                        ProgressThresholds = new List<int> { 25, 105 }
                    }
                }
            }));

        // 2. Save multi-provider PrintProgress rules with unsorted/duplicate milestones
        var saved = await _deviceAppService.UpdateNotificationSettingsAsync(dev.Id, new UpdateDeviceNotificationSettingsDto
        {
            ConcurrencyStamp = initial.ConcurrencyStamp,
            Rules = new List<UpsertDeviceNotificationRuleDto>
            {
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.PrintProgress,
                    ProviderName = "Console",
                    IsEnabled = true,
                    ProgressThresholds = new List<int> { 90, 25, 75, 50, 25 },
                    CustomTemplate = "[{DeviceName}] {FileName} -> {Progress}"
                },
                new()
                {
                    TriggerState = PrinterNotificationTriggerState.PrintProgress,
                    ProviderName = "FixedBuzz",
                    IsEnabled = true,
                    ProgressThresholds = new List<int> { 80, 100 }
                }
            }
        });

        var consoleRule = saved.Rules.Single(r => r.ProviderName == "Console");
        consoleRule.ProgressThresholds.ShouldBe(new[] { 25, 50, 75, 90 });

        var buzzRule = saved.Rules.Single(r => r.ProviderName == "FixedBuzz");
        buzzRule.ProgressThresholds.ShouldBe(new[] { 80, 100 });

        // Test send uses configured milestone preview
        await _deviceAppService.SendTestNotificationAsync(dev.Id, new SendTestDeviceNotificationDto
        {
            TriggerState = PrinterNotificationTriggerState.PrintProgress,
            ProviderName = "Console",
            CustomTemplate = "TEST {DeviceName} {Progress}",
            ProgressThresholds = new List<int> { 35, 70 }
        });

        notifySink.Entries.TryDequeue(out var testEntry).ShouldBeTrue();
        testEntry.Context.IsTest.ShouldBeTrue();
        testEntry.Context.ProgressPercent.ShouldBe(35);
        testEntry.Context.RenderedContent.ShouldBe("TEST Progress Milestone P1S 35%");
        notifySink.Clear();

        // 3. Connect session: ConcurrentFakePrinter starts mid-print at RUNNING 55% -> baseline suppresses 25% & 50%
        await _runtimeAppService.ConnectAsync(dev.Id);
        var sessionManager = GetRequiredService<IPrinterSessionManager>();
        var fakePrinter = (ConcurrentFakePrinter)sessionManager.TryGetActiveClient(null, dev.Id).ShouldNotBeNull();
        notifySink.Entries.ShouldBeEmpty();

        // 55% -> 60% crosses no configured milestone
        await fakePrinter.TriggerProgressUpdateAsync(60);
        notifySink.Entries.ShouldBeEmpty();

        // 60% -> 75% hits Console (75%), does not hit FixedBuzz (80%, 100%)
        await fakePrinter.TriggerProgressUpdateAsync(75);
        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryDequeue(out var hit75).ShouldBeTrue();
        hit75.ProviderName.ShouldBe("Console");
        hit75.Context.TriggerState.ShouldBe(PrinterNotificationTriggerState.PrintProgress);
        hit75.Context.ProgressPercent.ShouldBe(75);
        hit75.Context.RenderedContent.ShouldBe("[Progress Milestone P1S] Benchy -> 75%");

        // Duplicate 75% report or pause/resume at 75% does not re-trigger
        await fakePrinter.TriggerProgressUpdateAsync(75);
        await fakePrinter.TriggerProgressUpdateAsync(75, GcodeStateEnum.PAUSE, PrintStatusEnum.PAUSED_USER);
        await fakePrinter.TriggerProgressUpdateAsync(75, GcodeStateEnum.RUNNING, PrintStatusEnum.PRINTING);
        notifySink.Entries.ShouldBeEmpty();

        // 75% -> 82% jumps over 80% -> FixedBuzz triggers once
        await fakePrinter.TriggerProgressUpdateAsync(82);
        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryDequeue(out var hit80Jump).ShouldBeTrue();
        hit80Jump.ProviderName.ShouldBe("FixedBuzz");
        hit80Jump.Context.ProgressPercent.ShouldBe(82);

        // 82% -> 90% -> Console triggers 90%
        await fakePrinter.TriggerProgressUpdateAsync(90);
        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryDequeue(out var hit90).ShouldBeTrue();
        hit90.ProviderName.ShouldBe("Console");
        hit90.Context.RenderedContent.ShouldBe("[Progress Milestone P1S] Benchy -> 90%");

        // 90% -> 100% on transition to FINISH -> FixedBuzz triggers 100% once
        await fakePrinter.TriggerProgressUpdateAsync(100, GcodeStateEnum.FINISH, PrintStatusEnum.IDLE);
        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryDequeue(out var hit100).ShouldBeTrue();
        hit100.ProviderName.ShouldBe("FixedBuzz");
        hit100.Context.ProgressPercent.ShouldBe(100);

        // Subsequent FINISH / PREPARE packet still carrying leftover 100% from previous job must NOT re-fire!
        await fakePrinter.TriggerProgressUpdateAsync(100, GcodeStateEnum.FINISH, PrintStatusEnum.IDLE);
        await fakePrinter.TriggerProgressUpdateAsync(100, GcodeStateEnum.PREPARE, PrintStatusEnum.HEATBED_PREHEATING);
        await fakePrinter.TriggerProgressUpdateAsync(100, GcodeStateEnum.RUNNING, PrintStatusEnum.PRINTING);
        notifySink.Entries.ShouldBeEmpty();

        // 4. New print job resets to 0% and climbs to 25% -> 25% milestone fires cleanly for the new job
        await fakePrinter.TriggerProgressUpdateAsync(0, GcodeStateEnum.PREPARE, PrintStatusEnum.HEATBED_PREHEATING, "gear.3mf", "Gear", "task-2");
        await fakePrinter.TriggerProgressUpdateAsync(25, GcodeStateEnum.RUNNING, PrintStatusEnum.PRINTING, "gear.3mf", "Gear", "task-2");

        notifySink.Entries.Count.ShouldBe(1);
        notifySink.Entries.TryDequeue(out var newJob25).ShouldBeTrue();
        newJob25.ProviderName.ShouldBe("Console");
        newJob25.Context.RenderedContent.ShouldBe("[Progress Milestone P1S] Gear -> 25%");
    }
}
