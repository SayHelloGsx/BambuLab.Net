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
