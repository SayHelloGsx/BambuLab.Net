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
