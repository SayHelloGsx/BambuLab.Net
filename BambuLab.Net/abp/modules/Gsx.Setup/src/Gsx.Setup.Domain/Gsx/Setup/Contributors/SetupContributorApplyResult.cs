using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Microsoft.Extensions.Localization;
using Volo.Abp;

namespace Gsx.Setup.Contributors;

public sealed class SetupContributorApplyResult
{
    public bool Succeeded { get; init; } = true;

    public string? Message { get; init; }

    public bool RequiresHostReload { get; init; }

    public List<SetupValidationIssueModel> Issues { get; init; } = new();

    public static SetupContributorApplyResult Success(string? message = null, bool requiresHostReload = false)
    {
        return new SetupContributorApplyResult
        {
            Succeeded = true,
            Message = message,
            RequiresHostReload = requiresHostReload
        };
    }

    public static SetupContributorApplyResult Failure(
        string message,
        IEnumerable<SetupValidationIssueModel>? issues = null)
    {
        return new SetupContributorApplyResult
        {
            Succeeded = false,
            Message = message,
            Issues = issues != null ? new List<SetupValidationIssueModel>(issues) : new List<SetupValidationIssueModel>()
        };
    }
}
