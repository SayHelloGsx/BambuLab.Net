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
    public bool SupportsDualExtruder { get; set; }
    public int? ActiveExtruderIndex { get; set; }
    public float? NozzleTemperature { get; set; }
    public float? LeftNozzleTemperature { get; set; }
    public float? BedTemperature { get; set; }
    public int EnabledNotificationCount { get; set; }

    public string ConcurrencyStamp { get; set; } = string.Empty;
}
