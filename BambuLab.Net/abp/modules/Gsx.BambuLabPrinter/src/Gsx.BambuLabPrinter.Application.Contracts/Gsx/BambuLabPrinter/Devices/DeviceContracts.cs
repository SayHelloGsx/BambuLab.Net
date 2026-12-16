using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Localization.Devices;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public class DeviceDto : ExtensibleAuditedEntityDto<Guid>, IHasConcurrencyStamp
{
    public Guid OwnerId { get; set; }
    public Guid? AccountId { get; set; }
    public string? AccountName { get; set; }
    public string Serial { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public PrinterConnectionMode ConnectionMode { get; set; }
    public string? IpAddress { get; set; }
    public bool HasAccessCode { get; set; }
    public bool IsEnabled { get; set; }
    public bool AutoConnect { get; set; }

    public BambuSessionState SessionState { get; set; }
    public bool IsMqttConnected { get; set; }
    public bool IsPrinterOnline { get; set; }
    public DateTime? LastReportAtUtc { get; set; }
    public string? CurrentGcodeState { get; set; }
    public int? CurrentProgressPercent { get; set; }
    public int? RemainingMinutes { get; set; }
    public float? NozzleTemperature { get; set; }
    public float? BedTemperature { get; set; }
    public int EnabledNotificationCount { get; set; }

    public string ConcurrencyStamp { get; set; } = string.Empty;
}

public class DeviceFromCloudDto
{
    public string Serial { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ModelName { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public bool Online { get; set; }
    public string PrintStatus { get; set; } = string.Empty;
    public bool AlreadyImported { get; set; }
}

public class CloudDeviceImportItemDto
{
    [Required]
    [StringLength(DeviceConsts.MaxSerialLength)]
    public string Serial { get; set; } = string.Empty;

    [StringLength(DeviceConsts.MaxIpAddressLength)]
    public string? LanIpAddress { get; set; }

    public bool AutoConnect { get; set; }
}

public class ImportCloudDevicesDto
{
    [Required]
    public Guid AccountId { get; set; }

    [Required]
    [MinLength(1)]
    public List<CloudDeviceImportItemDto> Items { get; set; } = new();
}

public class CreateLanDeviceDto
{
    [Required]
    [StringLength(DeviceConsts.MaxSerialLength)]
    public string Serial { get; set; } = string.Empty;

    [Required]
    [StringLength(DeviceConsts.MaxNameLength)]
    public string Name { get; set; } = string.Empty;

    [StringLength(DeviceConsts.MaxModelNameLength)]
    public string ModelName { get; set; } = "LAN";

    [StringLength(DeviceConsts.MaxProductNameLength)]
    public string ProductName { get; set; } = "Bambu Printer";

    [Required]
    [StringLength(DeviceConsts.MaxIpAddressLength)]
    public string IpAddress { get; set; } = string.Empty;

    [Required]
    [DisableAuditing]
    [StringLength(64)]
    public string AccessCode { get; set; } = string.Empty;

    public bool AutoConnect { get; set; } = true;
}

public class UpdateDeviceDto : IHasConcurrencyStamp
{
    [Required]
    [StringLength(DeviceConsts.MaxNameLength)]
    public string Name { get; set; } = string.Empty;

    public bool IsEnabled { get; set; } = true;

    public bool AutoConnect { get; set; }

    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;
}

public class ConfigureDeviceConnectionDto : IHasConcurrencyStamp
{
    public PrinterConnectionMode ConnectionMode { get; set; }

    [StringLength(DeviceConsts.MaxIpAddressLength)]
    public string? IpAddress { get; set; }

    [DisableAuditing]
    [StringLength(64)]
    public string? AccessCode { get; set; }

    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;
}

public class DeviceGetListInput : PagedAndSortedResultRequestDto
{
    public Guid? OwnerId { get; set; }
    public Guid? AccountId { get; set; }
    public PrinterConnectionMode? ConnectionMode { get; set; }
    public string? Filter { get; set; }
}

public interface IDeviceAppService : IApplicationService
{
    Task<DeviceDto> GetAsync(Guid id);
    Task<PagedResultDto<DeviceDto>> GetListAsync(DeviceGetListInput input);
    Task<List<DeviceFromCloudDto>> GetCloudDevicesAsync(Guid accountId);
    Task<List<DeviceDto>> ImportFromCloudAsync(ImportCloudDevicesDto input);
    Task<DeviceDto> CreateLanDeviceAsync(CreateLanDeviceDto input);
    Task<DeviceDto> UpdateAsync(Guid id, UpdateDeviceDto input);
    Task<DeviceDto> ConfigureConnectionAsync(Guid id, ConfigureDeviceConnectionDto input);
    Task<DeviceDto> SyncFromCloudAsync(Guid id, ConcurrencyStampInputDto input);
    Task<DeviceNotificationSettingsDto> GetNotificationSettingsAsync(Guid id);
    Task<DeviceNotificationSettingsDto> UpdateNotificationSettingsAsync(Guid id, UpdateDeviceNotificationSettingsDto input);
    Task SendTestNotificationAsync(Guid id, SendTestDeviceNotificationDto input);
    Task DeleteAsync(Guid id);
}
