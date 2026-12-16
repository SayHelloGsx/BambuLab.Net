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

public class CloudDeviceImportItemDto
{
    [Required]
    [StringLength(DeviceConsts.MaxSerialLength)]
    public string Serial { get; set; } = string.Empty;

    [StringLength(DeviceConsts.MaxIpAddressLength)]
    public string? LanIpAddress { get; set; }

    public bool AutoConnect { get; set; }
}
