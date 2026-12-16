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
