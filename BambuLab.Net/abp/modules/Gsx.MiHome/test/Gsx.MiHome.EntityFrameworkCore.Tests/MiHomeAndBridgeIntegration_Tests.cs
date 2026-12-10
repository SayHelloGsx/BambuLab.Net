using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.EntityFrameworkCore;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Notifications.MiHome;
using Gsx.MiHome.Accounts;
using Gsx.MiHome.EntityFrameworkCore;
using Gsx.MiHome.Integration;
using Gsx.MiHome.Speakers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using MiHome.Sdk;
using MiHome.Sdk.Http;
using MiHome.Sdk.Spec;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Guids;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Xunit;

namespace Gsx.MiHome;

public static class MiHomeTestUsers
{
    public static readonly Guid UserAId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");
    public static readonly Guid UserBId = Guid.Parse("7b915810-4c6e-4187-85ea-93c70f230992");
    public static readonly Guid AdminId = Guid.Parse("f9a3d102-88a4-4f9e-a741-552cd31042c2");

    public static ClaimsPrincipal CreatePrincipal(Guid userId, string userName, bool manageAll = false)
    {
        var claims = new List<Claim>
        {
            new(AbpClaimTypes.UserId, userId.ToString()),
            new(AbpClaimTypes.UserName, userName)
        };

        if (manageAll)
        {
            claims.Add(new Claim("TestGrantManageAll", "true"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }
}

[Dependency(ReplaceServices = true)]
public class MiHomeTestPrincipalAccessor : ThreadCurrentPrincipalAccessor
{
    protected override ClaimsPrincipal GetClaimsPrincipal() =>
        MiHomeTestUsers.CreatePrincipal(MiHomeTestUsers.UserAId, "userA");
}

public class MiHomeTestPermissionChecker : IPermissionChecker
{
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    public MiHomeTestPermissionChecker(ICurrentPrincipalAccessor principalAccessor)
    {
        _principalAccessor = principalAccessor;
    }

    public Task<bool> IsGrantedAsync(string name) =>
        IsGrantedAsync(_principalAccessor.Principal, name);

    public Task<bool> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string name)
    {
        if (claimsPrincipal == null)
        {
            return Task.FromResult(false);
        }

        if (name.EndsWith(".ManageAll", StringComparison.Ordinal))
        {
            return Task.FromResult(claimsPrincipal.HasClaim("TestGrantManageAll", "true"));
        }

        return Task.FromResult(true);
    }

    public Task<MultiplePermissionGrantResult> IsGrantedAsync(string[] names) =>
        IsGrantedAsync(_principalAccessor.Principal, names);

    public async Task<MultiplePermissionGrantResult> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string[] names)
    {
        var res = new MultiplePermissionGrantResult();
        foreach (var n in names)
        {
            res.Result[n] = await IsGrantedAsync(claimsPrincipal, n)
                ? PermissionGrantResult.Granted
                : PermissionGrantResult.Prohibited;
        }

        return res;
    }
}

public class FakeMiHomePassportClient : IMiHomePassportClient
{
    public MiHomeQrPollStatus NextPollStatus { get; set; } = MiHomeQrPollStatus.Succeeded;
    public string NextUserId { get; set; } = "88001122";

    public Task<MiHomeQrLoginTicket> StartQrLoginAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new MiHomeQrLoginTicket
        {
            QrImageUrl = "https://account.xiaomi.com/longPolling/qr?test=1",
            LoginUrl = "https://account.xiaomi.com/longPolling/login?test=1",
            LongPollUrl = "https://c3.lp.account.xiaomi.com/lp/test",
            DeviceId = "TESTDEVICEID1",
            TimeoutSeconds = 120,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(2)
        });
    }

    public Task<MiHomeQrPollResult> PollQrLoginAsync(
        MiHomeQrLoginTicket ticket,
        TimeSpan? pollWaitTimeout = null,
        CancellationToken cancellationToken = default)
    {
        if (NextPollStatus == MiHomeQrPollStatus.Pending)
        {
            return Task.FromResult(new MiHomeQrPollResult(MiHomeQrPollStatus.Pending));
        }

        return Task.FromResult(new MiHomeQrPollResult(
            MiHomeQrPollStatus.Succeeded,
            new MiHomeSession
            {
                XiaomiUserId = NextUserId,
                CUserId = "c_user_test",
                ServiceToken = "st_qr_123",
                Ssecurity = "MDEyMzQ1Njc4OWFiY2RlZg==",
                PassToken = "pt_qr_123",
                DeviceId = ticket.DeviceId,
                ExpiresAtUtc = DateTime.UtcNow.AddDays(25)
            }));
    }

    public Task<MiHomeSession> RefreshSessionAsync(
        string xiaomiUserId,
        string passToken,
        string? deviceId = null,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new MiHomeSession
        {
            XiaomiUserId = xiaomiUserId,
            ServiceToken = "st_refreshed_999",
            Ssecurity = "MDEyMzQ1Njc4OWFiY2RlZg==",
            PassToken = passToken,
            DeviceId = deviceId ?? "TESTDEVICEID1",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(28)
        });
    }
}

public class FakeMiHomeCloudClient : IMiHomeCloudClient
{
    public List<(string Did, int Siid, int Aiid, string Text)> SpokenCalls { get; } = new();

    public List<MiHomeDeviceInfo> CloudDevices { get; set; } = new()
    {
        new MiHomeDeviceInfo { Did = "1001", Name = "客厅小爱音箱Pro", Model = "xiaomi.wifispeaker.lx06", IsOnline = true },
        new MiHomeDeviceInfo { Did = "1002", Name = "书房小爱Play增强版", Model = "xiaomi.wifispeaker.l05c", IsOnline = true },
        new MiHomeDeviceInfo { Did = "2001", Name = "卧室吸顶灯", Model = "yeelink.light.ceiling1", IsOnline = true }
    };

    public Task<IReadOnlyList<MiHomeDeviceInfo>> GetDevicesAsync(
        MiHomeSession session,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MiHomeDeviceInfo>>(CloudDevices);

    public Task<MiHomeActionResult> CallActionAsync(
        MiHomeSession session,
        string did,
        int siid,
        int aiid,
        IReadOnlyList<object>? arguments = null,
        CancellationToken cancellationToken = default)
    {
        var text = arguments?.FirstOrDefault()?.ToString() ?? string.Empty;
        SpokenCalls.Add((did, siid, aiid, text));
        return Task.FromResult(new MiHomeActionResult(0, "ok", 0, 12));
    }

    public Task<bool> ValidateSessionAsync(
        MiHomeSession session,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}

public class FakeMiotSpecClient : IMiotSpecClient
{
    private readonly MiotSpecClient _default = new();

    public bool IsLikelySpeakerCandidate(string? model, string? deviceName = null) =>
        _default.IsLikelySpeakerCandidate(model, deviceName);

    public Task<MiotSpecTtsAction?> ResolveXiaoAiTtsActionAsync(
        string model,
        CancellationToken cancellationToken = default)
    {
        return model switch
        {
            "xiaomi.wifispeaker.lx06" => Task.FromResult<MiotSpecTtsAction?>(
                new MiotSpecTtsAction(model, "urn:lx06", 5, 1, "Intelligent Speaker", "Play Text")),
            "xiaomi.wifispeaker.l05c" => Task.FromResult<MiotSpecTtsAction?>(
                new MiotSpecTtsAction(model, "urn:l05c", 5, 3, "Intelligent Speaker", "Play Text")),
            _ => Task.FromResult<MiotSpecTtsAction?>(null)
        };
    }
}

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(AbpTestBaseModule),
    typeof(AbpAuthorizationModule),
    typeof(AbpGuidsModule),
    typeof(AbpEntityFrameworkCoreSqliteModule),
    typeof(MiHomeApplicationModule),
    typeof(MiHomeEntityFrameworkCoreModule),
    typeof(BambuLabPrinterEntityFrameworkCoreModule),
    typeof(BambuLabPrinterNotificationsMiHomeModule)
)]
public class MiHomeEntityFrameworkCoreTestModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        PreConfigure<BambuLabPrinter.BambuLabPrinterOptions>(opt =>
        {
            opt.EnableBackgroundWorker = false;
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.Configure<BambuLabPrinter.BambuLabPrinterOptions>(opt =>
        {
            opt.EnableBackgroundWorker = false;
        });

        context.Services.Replace(ServiceDescriptor.Singleton<ICurrentPrincipalAccessor, MiHomeTestPrincipalAccessor>());
        context.Services.Replace(ServiceDescriptor.Transient<IPermissionChecker, MiHomeTestPermissionChecker>());
        context.Services.Replace(ServiceDescriptor.Singleton<IMiHomePassportClient, FakeMiHomePassportClient>());
        context.Services.Replace(ServiceDescriptor.Singleton<IMiHomeCloudClient, FakeMiHomeCloudClient>());
        context.Services.Replace(ServiceDescriptor.Singleton<IMiotSpecClient, FakeMiotSpecClient>());

        context.Services.AddAlwaysDisableUnitOfWorkTransaction();

        var sqliteConnection = CreateDatabaseAndGetConnection();
        Configure<AbpDbContextOptions>(options =>
        {
            options.Configure(cfg => cfg.DbContextOptions.UseSqlite(sqliteConnection));
        });
    }

    private static SqliteConnection CreateDatabaseAndGetConnection()
    {
        var connection = new AbpUnitTestSqliteConnection("Data Source=:memory:");
        connection.Open();

        new MiHomeDbContext(
            new DbContextOptionsBuilder<MiHomeDbContext>().UseSqlite(connection).Options
        ).GetService<IRelationalDatabaseCreator>().CreateTables();

        new BambuLabPrinterDbContext(
            new DbContextOptionsBuilder<BambuLabPrinterDbContext>().UseSqlite(connection).Options
        ).GetService<IRelationalDatabaseCreator>().CreateTables();

        return connection;
    }
}

public class MiHomeAndBridgeIntegration_Tests : AbpIntegratedTest<MiHomeEntityFrameworkCoreTestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task QrLogin_SyncSpeakers_And_XiaoAiBridgeMultiSpeakerBroadcast_Succeeds()
    {
        var accountApp = GetRequiredService<IMiHomeAccountAppService>();
        var speakerApp = GetRequiredService<IMiHomeSpeakerAppService>();
        var resolver = GetRequiredService<IBambuNotificationProviderResolver>();
        var fakeCloud = (FakeMiHomeCloudClient)GetRequiredService<IMiHomeCloudClient>();
        var localizer = GetRequiredService<IStringLocalizerFactory>().CreateDefaultOrNull()!;

        // 1. Start & complete QR login
        var qrStart = await accountApp.StartQrLoginAsync();
        qrStart.TicketId.ShouldNotBeNullOrWhiteSpace();

        var pollRes = await accountApp.PollQrLoginAsync(new PollMiHomeQrLoginInputDto
        {
            TicketId = qrStart.TicketId,
            DisplayName = "家庭米家账号"
        });
        pollRes.Status.ShouldBe(MiHomeQrLoginPollStatus.Succeeded);
        pollRes.Account.ShouldNotBeNull();
        pollRes.Account!.HasValidSession.ShouldBeTrue();

        // 2. Sync speakers from cloud: filters out ceiling light and resolves Pro (5/1) + Play Enhanced (5/3)
        var syncRes = await speakerApp.SyncFromCloudAsync(new SyncMiHomeSpeakersInputDto
        {
            AccountId = pollRes.Account.Id,
            IncludeAllDevices = false
        });
        syncRes.TotalCloudDevices.ShouldBe(3);
        syncRes.AddedCount.ShouldBe(2);

        var pro = syncRes.Speakers.Single(s => s.Did == "1001");
        var play = syncRes.Speakers.Single(s => s.Did == "1002");
        pro.TtsSiid.ShouldBe(5);
        pro.TtsAiid.ShouldBe(1);
        play.TtsSiid.ShouldBe(5);
        play.TtsAiid.ShouldBe(3);

        // 3. Verify XiaoAiNotificationProvider is registered and exposes multiselect speaker options for UserA
        var xiaoAiProvider = resolver.Find(XiaoAiNotificationProvider.ProviderName);
        xiaoAiProvider.ShouldNotBeNull();
        xiaoAiProvider!.SupportsCustomContent.ShouldBeTrue();

        var parameters = await xiaoAiProvider.GetParametersAsync(MiHomeTestUsers.UserAId, localizer);
        parameters.Count.ShouldBe(1);
        parameters[0].Key.ShouldBe(XiaoAiNotificationProvider.SpeakerIdsParameterKey);
        parameters[0].InputType.ShouldBe("multiselect");
        parameters[0].Options.Count.ShouldBe(2);

        // 4. Dispatch notification through XiaoAiNotificationProvider to BOTH speakers simultaneously
        fakeCloud.SpokenCalls.Clear();
        await xiaoAiProvider.SendAsync(new PrinterNotificationContext
        {
            OwnerId = MiHomeTestUsers.UserAId,
            DeviceId = Guid.NewGuid(),
            DeviceName = "工作室 H2D",
            Serial = "01P00A000001",
            TriggerState = PrinterNotificationTriggerState.Finish,
            TriggerStateDisplayName = "打印完成",
            RenderedContent = "[工作室 H2D] 已完成打印任务：benchy_v2.3mf（进度：100%），请及时取件。",
            Parameters = new Dictionary<string, string>
            {
                [XiaoAiNotificationProvider.SpeakerIdsParameterKey] = $"{pro.Id},{play.Id}"
            }
        });

        const string expectedCleanSpeech = "工作室H2D已完成打印任务benchyv2.3mf进度100，请及时取件。";
        fakeCloud.SpokenCalls.Count.ShouldBe(2);
        fakeCloud.SpokenCalls.ShouldContain(c => c.Did == "1001" && c.Siid == 5 && c.Aiid == 1 && c.Text == expectedCleanSpeech);
        fakeCloud.SpokenCalls.ShouldContain(c => c.Did == "1002" && c.Siid == 5 && c.Aiid == 3 && c.Text == expectedCleanSpeech);
    }

    [Fact]
    public async Task OwnershipIsolation_And_ConcurrencyStampConflict_AreEnforced()
    {
        var accountApp = GetRequiredService<IMiHomeAccountAppService>();
        var speakerApp = GetRequiredService<IMiHomeSpeakerAppService>();
        var principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();

        var bound = await accountApp.BindByTokenAsync(new BindMiHomeAccountByTokenDto
        {
            XiaomiUserId = "990011",
            ServiceToken = "st_manual",
            Ssecurity = "MDEyMzQ1Njc4OWFiY2RlZg==",
            DisplayName = "UserA Manual"
        });

        var synced = await speakerApp.SyncFromCloudAsync(new SyncMiHomeSpeakersInputDto
        {
            AccountId = bound.Id
        });
        var speaker = synced.Speakers.First();

        // Stale ConcurrencyStamp update throws AbpDbConcurrencyException
        await speakerApp.UpdateAsync(speaker.Id, new UpdateMiHomeSpeakerDto
        {
            Name = "主卧小爱音箱",
            TtsSiid = speaker.TtsSiid,
            TtsAiid = speaker.TtsAiid,
            IsEnabled = true,
            ConcurrencyStamp = speaker.ConcurrencyStamp
        });

        await Should.ThrowAsync<AbpDbConcurrencyException>(async () =>
        {
            await speakerApp.UpdateAsync(speaker.Id, new UpdateMiHomeSpeakerDto
            {
                Name = "过期并发覆盖",
                TtsSiid = speaker.TtsSiid,
                TtsAiid = speaker.TtsAiid,
                IsEnabled = false,
                ConcurrencyStamp = speaker.ConcurrencyStamp // stale stamp!
            });
        });

        // UserB cannot see or control UserA's account or speaker
        using (principalAccessor.Change(MiHomeTestUsers.CreatePrincipal(MiHomeTestUsers.UserBId, "userB")))
        {
            var userBAccounts = await accountApp.GetListAsync(new MiHomeAccountGetListInput());
            userBAccounts.TotalCount.ShouldBe(0);

            await Should.ThrowAsync<BusinessException>(async () =>
            {
                await speakerApp.SpeakAsync(speaker.Id, new SpeakMiHomeTextInputDto { Text = "越权测试" });
            });
        }

        // Admin with ManageAll can list UserA's accounts
        using (principalAccessor.Change(MiHomeTestUsers.CreatePrincipal(MiHomeTestUsers.AdminId, "admin", manageAll: true)))
        {
            var allAccounts = await accountApp.GetListAsync(new MiHomeAccountGetListInput());
            allAccounts.TotalCount.ShouldBeGreaterThanOrEqualTo(1);
        }
    }
}
