using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

public sealed class SetupFieldDescriptorModel
{
    public string Key { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Placeholder { get; set; }

    public SetupFieldInputType InputType { get; set; } = SetupFieldInputType.Text;

    public bool IsRequired { get; set; }

    public bool IsSecret { get; set; }

    public string? CurrentValue { get; set; }

    public string? DefaultValue { get; set; }

    public bool HasExistingValue { get; set; }

    public int? MinLength { get; set; }

    public int? MaxLength { get; set; }

    public string? RegexPattern { get; set; }

    public string? RegexErrorMessage { get; set; }

    public List<SetupFieldOptionModel> Options { get; set; } = new();

    public SetupFieldVisibilityCondition? Visibility { get; set; }
}
