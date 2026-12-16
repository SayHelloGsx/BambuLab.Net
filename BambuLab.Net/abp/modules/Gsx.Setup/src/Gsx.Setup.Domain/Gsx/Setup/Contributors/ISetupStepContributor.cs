using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Microsoft.Extensions.Localization;
using Volo.Abp;

namespace Gsx.Setup.Contributors;

public interface ISetupStepContributor
{
    string StepId { get; }

    int Order { get; }

    bool IsRequired => true;

    bool AllowWebSetup => true;

    bool AllowCliReconfigure => true;

    Task<SetupStepDescriptorModel> DescribeAsync(
        SetupDescribeContext context,
        CancellationToken cancellationToken = default);

    Task<SetupValidationResultModel> ValidateAndTestAsync(
        SetupExecutionContext context,
        CancellationToken cancellationToken = default);

    Task<SetupContributorApplyResult> ApplyAsync(
        SetupExecutionContext context,
        CancellationToken cancellationToken = default);
}
