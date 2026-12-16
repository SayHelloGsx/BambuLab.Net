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

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class DeviceToDtoMapper : MapperBase<Device, DeviceDto>
{
    public override DeviceDto Map(Device source)
    {
        var dto = MapCore(source);
        dto.HasAccessCode = !string.IsNullOrWhiteSpace(source.EncryptedAccessCode);
        dto.EnabledNotificationCount = source.NotificationRules?.Count(r => r.IsEnabled) ?? 0;
        source.MapExtraPropertiesTo(dto, MappingPropertyDefinitionChecks.None);
        return dto;
    }

    public override void Map(Device source, DeviceDto destination)
    {
        MapCore(source, destination);
        destination.HasAccessCode = !string.IsNullOrWhiteSpace(source.EncryptedAccessCode);
        destination.EnabledNotificationCount = source.NotificationRules?.Count(r => r.IsEnabled) ?? 0;
        source.MapExtraPropertiesTo(destination, MappingPropertyDefinitionChecks.None);
    }

    [MapperIgnoreTarget(nameof(DeviceDto.AccountName))]
    [MapperIgnoreTarget(nameof(DeviceDto.HasAccessCode))]
    [MapperIgnoreTarget(nameof(DeviceDto.SessionState))]
    [MapperIgnoreTarget(nameof(DeviceDto.IsMqttConnected))]
    [MapperIgnoreTarget(nameof(DeviceDto.IsPrinterOnline))]
    [MapperIgnoreTarget(nameof(DeviceDto.LastReportAtUtc))]
    [MapperIgnoreTarget(nameof(DeviceDto.CurrentGcodeState))]
    [MapperIgnoreTarget(nameof(DeviceDto.CurrentProgressPercent))]
    [MapperIgnoreTarget(nameof(DeviceDto.RemainingMinutes))]
    [MapperIgnoreTarget(nameof(DeviceDto.NozzleTemperature))]
    [MapperIgnoreTarget(nameof(DeviceDto.BedTemperature))]
    [MapperIgnoreTarget(nameof(DeviceDto.EnabledNotificationCount))]
    [MapperIgnoreTarget(nameof(DeviceDto.ExtraProperties))]
    private partial DeviceDto MapCore(Device source);

    [MapperIgnoreTarget(nameof(DeviceDto.AccountName))]
    [MapperIgnoreTarget(nameof(DeviceDto.HasAccessCode))]
    [MapperIgnoreTarget(nameof(DeviceDto.SessionState))]
    [MapperIgnoreTarget(nameof(DeviceDto.IsMqttConnected))]
    [MapperIgnoreTarget(nameof(DeviceDto.IsPrinterOnline))]
    [MapperIgnoreTarget(nameof(DeviceDto.LastReportAtUtc))]
    [MapperIgnoreTarget(nameof(DeviceDto.CurrentGcodeState))]
    [MapperIgnoreTarget(nameof(DeviceDto.CurrentProgressPercent))]
    [MapperIgnoreTarget(nameof(DeviceDto.RemainingMinutes))]
    [MapperIgnoreTarget(nameof(DeviceDto.NozzleTemperature))]
    [MapperIgnoreTarget(nameof(DeviceDto.BedTemperature))]
    [MapperIgnoreTarget(nameof(DeviceDto.EnabledNotificationCount))]
    [MapperIgnoreTarget(nameof(DeviceDto.ExtraProperties))]
    private partial void MapCore(Device source, DeviceDto destination);
}
