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

public abstract class MiHomeAppServiceBase : ApplicationService
{
    protected Volo.Abp.Threading.ICancellationTokenProvider CancellationTokenProvider =>
        LazyServiceProvider.LazyGetRequiredService<Volo.Abp.Threading.ICancellationTokenProvider>();

    protected MiHomeAppServiceBase()
    {
        LocalizationResource = typeof(MiHomeResource);
        ObjectMapperContext = typeof(MiHomeApplicationModule);
    }
}
