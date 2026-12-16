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
