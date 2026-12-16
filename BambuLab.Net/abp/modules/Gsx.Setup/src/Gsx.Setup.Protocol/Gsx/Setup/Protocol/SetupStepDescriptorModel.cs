using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

public sealed class SetupStepDescriptorModel
{
    public string StepId { get; set; } = string.Empty;

    public int Order { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsRequired { get; set; } = true;

    public bool IsCompleted { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public bool AllowWebSetup { get; set; } = true;

    public bool AllowCliReconfigure { get; set; } = true;

    public List<SetupFieldDescriptorModel> Fields { get; set; } = new();
}
