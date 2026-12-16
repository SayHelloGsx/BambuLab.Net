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

public class BindBambuLabAccountResultDto
{
    public AccountBindResultStatus Status { get; set; }
    public string? TfaKey { get; set; }
    public BambuLabAccountDto? Account { get; set; }
}
