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
