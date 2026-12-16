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
