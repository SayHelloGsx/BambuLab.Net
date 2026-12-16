using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Localization.Accounts;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Accounts;

public class BambuLabAccountDto : ExtensibleAuditedEntityDto<Guid>, IHasConcurrencyStamp
{
    public Guid OwnerId { get; set; }
    public string Account { get; set; } = string.Empty;
    public BambuLabCloudTypeEnum CloudType { get; set; }
    public BambuAccountLoginMethod LoginMethod { get; set; }
    public string UserName { get; set; } = string.Empty;
    public bool HasValidSession { get; set; }
    public DateTime? TokenExpiresAtUtc { get; set; }
    public string ConcurrencyStamp { get; set; } = string.Empty;
}
