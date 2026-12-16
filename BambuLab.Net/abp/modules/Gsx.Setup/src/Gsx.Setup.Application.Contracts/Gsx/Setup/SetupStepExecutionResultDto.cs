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

public class SetupStepExecutionResultDto : IHasConcurrencyStamp
{
    public bool Succeeded { get; set; }

    public string StepId { get; set; } = string.Empty;

    public string? Message { get; set; }

    public bool RequiresHostReload { get; set; }

    public bool IsInitialized { get; set; }

    public string ConcurrencyStamp { get; set; } = string.Empty;

    public List<SetupValidationIssueDto> Issues { get; set; } = new();
}
