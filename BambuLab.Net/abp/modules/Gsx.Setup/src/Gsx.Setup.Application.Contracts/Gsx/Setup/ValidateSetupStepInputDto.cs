using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Gsx.Setup;

public class ValidateSetupStepInputDto
{
    [Required]
    [StringLength(SetupConsts.MaxStepIdLength)]
    public string StepId { get; set; } = string.Empty;

    [DisableAuditing]
    public Dictionary<string, string?> Values { get; set; } = new();
}
