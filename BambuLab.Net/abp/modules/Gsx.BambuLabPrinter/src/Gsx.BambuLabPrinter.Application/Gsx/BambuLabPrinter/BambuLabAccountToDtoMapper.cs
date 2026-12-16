using System;
using System.Linq;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Mapperly;
using Volo.Abp.ObjectExtending;
using Volo.Abp.Timing;

namespace Gsx.BambuLabPrinter;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class BambuLabAccountToDtoMapper : MapperBase<BambuLabAccount, BambuLabAccountDto>
{
    private readonly IClock _clock;

    public BambuLabAccountToDtoMapper(IClock clock)
    {
        _clock = clock;
    }

    public override BambuLabAccountDto Map(BambuLabAccount source)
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

    public override void Map(BambuLabAccount source, BambuLabAccountDto destination)
    {
        MapCore(source, destination);
        if (destination.TokenExpiresAtUtc.HasValue)
        {
            destination.TokenExpiresAtUtc = DateTime.SpecifyKind(destination.TokenExpiresAtUtc.Value, DateTimeKind.Utc);
        }
        destination.HasValidSession = source.HasValidSession(_clock.Now.ToUniversalTime());
        source.MapExtraPropertiesTo(destination, MappingPropertyDefinitionChecks.None);
    }

    [MapperIgnoreTarget(nameof(BambuLabAccountDto.HasValidSession))]
    [MapperIgnoreTarget(nameof(BambuLabAccountDto.ExtraProperties))]
    private partial BambuLabAccountDto MapCore(BambuLabAccount source);

    [MapperIgnoreTarget(nameof(BambuLabAccountDto.HasValidSession))]
    [MapperIgnoreTarget(nameof(BambuLabAccountDto.ExtraProperties))]
    private partial void MapCore(BambuLabAccount source, BambuLabAccountDto destination);
}
