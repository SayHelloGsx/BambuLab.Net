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
