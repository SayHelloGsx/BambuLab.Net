using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

public sealed class SetupStepExecutionResultModel
{
    public bool Succeeded { get; set; }

    public string StepId { get; set; } = string.Empty;

    public string? Message { get; set; }

    public bool RequiresHostReload { get; set; }

    public bool IsInitialized { get; set; }

    public string ConcurrencyStamp { get; set; } = string.Empty;

    public List<SetupValidationIssueModel> Issues { get; set; } = new();
}
