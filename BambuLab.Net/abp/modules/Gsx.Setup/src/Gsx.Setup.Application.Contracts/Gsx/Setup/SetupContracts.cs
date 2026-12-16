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

public static class SetupRemoteServiceConsts
{
    public const string RemoteServiceName = "Setup";
    public const string ModuleName = "setup";
}

public class SetupRuntimeStatusDto : IHasConcurrencyStamp
{
    public bool IsInitialized { get; set; }

    public DateTime? InitializedAtUtc { get; set; }

    public DateTime? LastUpdatedAtUtc { get; set; }

    public string ConcurrencyStamp { get; set; } = string.Empty;

    public bool IsDegradedSafeMode { get; set; }

    public string? SafeModeReason { get; set; }

    public string? ApplicationName { get; set; }

    public bool PendingHostReload { get; set; }
}

public class SetupFieldOptionDto
{
    public string Value { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string? Description { get; set; }
}

public class SetupFieldVisibilityConditionDto
{
    public string DependsOnFieldKey { get; set; } = string.Empty;

    public List<string> AllowedValues { get; set; } = new();
}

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

public class SetupStepDescriptorDto
{
    public string StepId { get; set; } = string.Empty;

    public int Order { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsRequired { get; set; }

    public bool IsCompleted { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public List<SetupFieldDescriptorDto> Fields { get; set; } = new();
}

public class SetupSchemaSnapshotDto
{
    public SetupRuntimeStatusDto Status { get; set; } = new();

    public List<SetupStepDescriptorDto> Steps { get; set; } = new();
}

public class SetupValidationIssueDto
{
    public string? FieldKey { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? Code { get; set; }
}

public class SetupValidationResultDto
{
    public bool Succeeded { get; set; }

    public string? SummaryMessage { get; set; }

    public List<SetupValidationIssueDto> Issues { get; set; } = new();
}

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

public class ValidateSetupStepInputDto
{
    [Required]
    [StringLength(SetupConsts.MaxStepIdLength)]
    public string StepId { get; set; } = string.Empty;

    [DisableAuditing]
    public Dictionary<string, string?> Values { get; set; } = new();
}

public class ApplySetupStepInputDto : IHasConcurrencyStamp
{
    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;

    [Required]
    [StringLength(SetupConsts.MaxStepIdLength)]
    public string StepId { get; set; } = string.Empty;

    [DisableAuditing]
    public Dictionary<string, string?> Values { get; set; } = new();

    public bool CompleteSetupAfterApply { get; set; }
}

public class CompleteSetupInputDto : IHasConcurrencyStamp
{
    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;
}

public interface ISetupWizardAppService : IApplicationService
{
    Task<SetupRuntimeStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<SetupSchemaSnapshotDto> GetSchemaAsync(CancellationToken cancellationToken = default);

    Task<SetupValidationResultDto> ValidateStepAsync(
        ValidateSetupStepInputDto input,
        CancellationToken cancellationToken = default);

    Task<SetupStepExecutionResultDto> ApplyStepAsync(
        ApplySetupStepInputDto input,
        CancellationToken cancellationToken = default);

    Task<SetupRuntimeStatusDto> CompleteSetupAsync(
        CompleteSetupInputDto input,
        CancellationToken cancellationToken = default);
}
