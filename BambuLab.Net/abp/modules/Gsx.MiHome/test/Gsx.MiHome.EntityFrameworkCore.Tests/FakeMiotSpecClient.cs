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
