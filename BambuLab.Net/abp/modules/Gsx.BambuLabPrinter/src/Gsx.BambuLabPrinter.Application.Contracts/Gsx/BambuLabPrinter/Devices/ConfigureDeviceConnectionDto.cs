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
