using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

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
