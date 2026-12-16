using System;
using Gsx.MiHome.Accounts;
using Gsx.MiHome.Localization;
using Gsx.MiHome.Speakers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MiHome.Sdk.Http;
using MiHome.Sdk.Spec;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Application;
using Volo.Abp.Application.Services;
using Volo.Abp.Caching;
using Volo.Abp.Mapperly;
using Volo.Abp.Modularity;
using Volo.Abp.ObjectExtending;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Timing;

namespace Gsx.MiHome;

[DependsOn(
    typeof(MiHomeDomainModule),
    typeof(MiHomeApplicationContractsModule),
    typeof(AbpDddApplicationModule),
    typeof(AbpMapperlyModule),
    typeof(AbpCachingModule)
)]
public class MiHomeApplicationModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddMapperlyObjectMapper<MiHomeApplicationModule>();

        context.Services.TryAddSingleton<IMiHomePassportClient>(_ => new MiHomePassportClient());
        context.Services.TryAddSingleton<IMiHomeCloudClient>(_ => new MiHomeCloudClient());
        context.Services.TryAddSingleton<IMiotSpecClient>(_ => new MiotSpecClient());

        Configure<AbpStringEncryptionOptions>(options =>
        {
            if (string.IsNullOrEmpty(options.DefaultPassPhrase))
            {
                options.DefaultPassPhrase = "GsxBambuLabPrinterDefaultKey2026!";
            }
        });
    }
}
