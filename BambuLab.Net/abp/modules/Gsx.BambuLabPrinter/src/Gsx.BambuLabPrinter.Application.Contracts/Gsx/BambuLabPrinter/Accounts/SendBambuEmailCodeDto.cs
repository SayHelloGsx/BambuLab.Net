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

public class SendBambuEmailCodeDto
{
    [Required]
    [StringLength(BambuLabAccountConsts.MaxAccountLength)]
    public string Email { get; set; } = string.Empty;

    public BambuLabCloudTypeEnum CloudType { get; set; } = BambuLabCloudTypeEnum.China;
}
