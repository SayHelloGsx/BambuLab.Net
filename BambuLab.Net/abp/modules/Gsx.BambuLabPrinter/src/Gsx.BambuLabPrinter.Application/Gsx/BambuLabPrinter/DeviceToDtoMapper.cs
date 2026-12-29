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
    [MapperIgnoreTarget(nameof(DeviceDto.SupportsDualExtruder))]
    [MapperIgnoreTarget(nameof(DeviceDto.ActiveExtruderIndex))]
    [MapperIgnoreTarget(nameof(DeviceDto.NozzleTemperature))]
    [MapperIgnoreTarget(nameof(DeviceDto.LeftNozzleTemperature))]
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
    [MapperIgnoreTarget(nameof(DeviceDto.SupportsDualExtruder))]
    [MapperIgnoreTarget(nameof(DeviceDto.ActiveExtruderIndex))]
    [MapperIgnoreTarget(nameof(DeviceDto.NozzleTemperature))]
    [MapperIgnoreTarget(nameof(DeviceDto.LeftNozzleTemperature))]
    [MapperIgnoreTarget(nameof(DeviceDto.BedTemperature))]
    [MapperIgnoreTarget(nameof(DeviceDto.EnabledNotificationCount))]
    [MapperIgnoreTarget(nameof(DeviceDto.ExtraProperties))]
    private partial void MapCore(Device source, DeviceDto destination);
}
