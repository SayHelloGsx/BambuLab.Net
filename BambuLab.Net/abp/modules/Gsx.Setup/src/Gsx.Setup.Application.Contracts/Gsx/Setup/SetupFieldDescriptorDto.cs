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

public class SetupFieldDescriptorDto
{
    public string Key { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? Placeholder { get; set; }

    public SetupFieldInputType InputType { get; set; }

    public bool IsRequired { get; set; }

    public bool IsSecret { get; set; }

    public string? CurrentValue { get; set; }

    public string? DefaultValue { get; set; }

    public bool HasExistingValue { get; set; }

    public int? MinLength { get; set; }

    public int? MaxLength { get; set; }

    public string? RegexPattern { get; set; }

    public string? RegexErrorMessage { get; set; }

    public List<SetupFieldOptionDto> Options { get; set; } = new();

    public SetupFieldVisibilityConditionDto? Visibility { get; set; }
}
