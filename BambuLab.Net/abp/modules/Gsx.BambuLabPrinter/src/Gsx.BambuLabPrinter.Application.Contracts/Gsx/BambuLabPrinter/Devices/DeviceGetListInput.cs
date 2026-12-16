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

public class DeviceGetListInput : PagedAndSortedResultRequestDto
{
    public Guid? OwnerId { get; set; }
    public Guid? AccountId { get; set; }
    public PrinterConnectionMode? ConnectionMode { get; set; }
    public string? Filter { get; set; }
}
