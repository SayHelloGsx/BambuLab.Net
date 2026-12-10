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

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class MiHomeAccountToDtoMapper : MapperBase<MiHomeAccount, MiHomeAccountDto>
{
    private readonly IClock _clock;

    public MiHomeAccountToDtoMapper(IClock clock)
    {
        _clock = clock;
    }

    public override MiHomeAccountDto Map(MiHomeAccount source)
    {
        var dto = MapCore(source);
        if (dto.TokenExpiresAtUtc.HasValue)
        {
            dto.TokenExpiresAtUtc = DateTime.SpecifyKind(dto.TokenExpiresAtUtc.Value, DateTimeKind.Utc);
        }

        dto.HasValidSession = source.HasValidSession(_clock.Now.ToUniversalTime());
        source.MapExtraPropertiesTo(dto, MappingPropertyDefinitionChecks.None);
        return dto;
    }

    public override void Map(MiHomeAccount source, MiHomeAccountDto destination)
    {
        MapCore(source, destination);
        if (destination.TokenExpiresAtUtc.HasValue)
        {
            destination.TokenExpiresAtUtc = DateTime.SpecifyKind(destination.TokenExpiresAtUtc.Value, DateTimeKind.Utc);
        }

        destination.HasValidSession = source.HasValidSession(_clock.Now.ToUniversalTime());
        source.MapExtraPropertiesTo(destination, MappingPropertyDefinitionChecks.None);
    }

    [MapperIgnoreTarget(nameof(MiHomeAccountDto.HasValidSession))]
    [MapperIgnoreTarget(nameof(MiHomeAccountDto.ExtraProperties))]
    private partial MiHomeAccountDto MapCore(MiHomeAccount source);

    [MapperIgnoreTarget(nameof(MiHomeAccountDto.HasValidSession))]
    [MapperIgnoreTarget(nameof(MiHomeAccountDto.ExtraProperties))]
    private partial void MapCore(MiHomeAccount source, MiHomeAccountDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class MiHomeSpeakerToDtoMapper : MapperBase<MiHomeSpeaker, MiHomeSpeakerDto>
{
    public override MiHomeSpeakerDto Map(MiHomeSpeaker source)
    {
        var dto = MapCore(source);
        source.MapExtraPropertiesTo(dto, MappingPropertyDefinitionChecks.None);
        return dto;
    }

    public override void Map(MiHomeSpeaker source, MiHomeSpeakerDto destination)
    {
        MapCore(source, destination);
        source.MapExtraPropertiesTo(destination, MappingPropertyDefinitionChecks.None);
    }

    [MapperIgnoreTarget(nameof(MiHomeSpeakerDto.AccountDisplayName))]
    [MapperIgnoreTarget(nameof(MiHomeSpeakerDto.ExtraProperties))]
    private partial MiHomeSpeakerDto MapCore(MiHomeSpeaker source);

    [MapperIgnoreTarget(nameof(MiHomeSpeakerDto.AccountDisplayName))]
    [MapperIgnoreTarget(nameof(MiHomeSpeakerDto.ExtraProperties))]
    private partial void MapCore(MiHomeSpeaker source, MiHomeSpeakerDto destination);
}
