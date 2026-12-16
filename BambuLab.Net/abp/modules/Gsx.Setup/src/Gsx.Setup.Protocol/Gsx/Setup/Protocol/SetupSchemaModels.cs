using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SetupFieldInputType
{
    Text = 0,
    Password = 1,
    Number = 2,
    Boolean = 3,
    Select = 4,
    MultiSelect = 5,
    Textarea = 6
}

public sealed class SetupFieldOptionModel
{
    public string Value { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string? Description { get; set; }
}

public sealed class SetupFieldVisibilityCondition
{
    public string DependsOnFieldKey { get; set; } = string.Empty;

    public List<string> AllowedValues { get; set; } = new();

    public bool IsSatisfied(IReadOnlyDictionary<string, string?>? currentValues)
    {
        if (string.IsNullOrWhiteSpace(DependsOnFieldKey) || AllowedValues.Count == 0)
        {
            return true;
        }

        if (currentValues == null)
        {
            return false;
        }

        string? actualValue = null;
        foreach (var pair in currentValues)
        {
            if (string.Equals(pair.Key, DependsOnFieldKey, StringComparison.OrdinalIgnoreCase))
            {
                actualValue = pair.Value;
                break;
            }
        }

        if (actualValue == null)
        {
            return false;
        }

        return AllowedValues.Any(v => string.Equals(v, actualValue, StringComparison.OrdinalIgnoreCase));
    }
}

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

public sealed class SetupValidationIssueModel
{
    public string? FieldKey { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? Code { get; set; }
}

public sealed class SetupValidationResultModel
{
    public bool Succeeded { get; set; }

    public string? SummaryMessage { get; set; }

    public List<SetupValidationIssueModel> Issues { get; set; } = new();

    public static SetupValidationResultModel Success(string? summaryMessage = null)
    {
        return new SetupValidationResultModel
        {
            Succeeded = true,
            SummaryMessage = summaryMessage
        };
    }

    public static SetupValidationResultModel Failure(
        string summaryMessage,
        IEnumerable<SetupValidationIssueModel>? issues = null)
    {
        return new SetupValidationResultModel
        {
            Succeeded = false,
            SummaryMessage = summaryMessage,
            Issues = issues?.ToList() ?? new List<SetupValidationIssueModel>()
        };
    }

    public static SetupValidationResultModel FieldError(string fieldKey, string message, string? code = null)
    {
        return new SetupValidationResultModel
        {
            Succeeded = false,
            SummaryMessage = message,
            Issues = new List<SetupValidationIssueModel>
            {
                new()
                {
                    FieldKey = fieldKey,
                    Message = message,
                    Code = code
                }
            }
        };
    }
}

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

public sealed class SetupRuntimeStatusModel
{
    public bool IsInitialized { get; set; }

    public DateTime? InitializedAtUtc { get; set; }

    public DateTime? LastUpdatedAtUtc { get; set; }

    public string ConcurrencyStamp { get; set; } = string.Empty;

    public bool IsDegradedSafeMode { get; set; }

    public string? SafeModeReason { get; set; }

    public string? ApplicationName { get; set; }

    public int HostProcessId { get; set; }

    public bool PendingHostReload { get; set; }
}

public sealed class SetupSchemaSnapshotModel
{
    public SetupRuntimeStatusModel Status { get; set; } = new();

    public List<SetupStepDescriptorModel> Steps { get; set; } = new();
}
