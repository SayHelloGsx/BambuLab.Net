using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Contributors;
using Gsx.Setup.Protocol;
using Gsx.Setup.State;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Xunit;

namespace Gsx.Setup;

public class FakeFirstStepContributor : ISetupStepContributor
{
    private readonly FakeStepTracker _tracker;

    public FakeFirstStepContributor(FakeStepTracker tracker)
    {
        _tracker = tracker;
    }

    public string StepId => "step-db";
    public int Order => 100;

    public Task<SetupStepDescriptorModel> DescribeAsync(SetupDescribeContext context, CancellationToken cancellationToken = default)
    {
        _tracker.AppliedFirstStepValues.TryGetValue("Conn", out var conn);
        return Task.FromResult(new SetupStepDescriptorModel
        {
            Title = "Database Step",
            Fields = new List<SetupFieldDescriptorModel>
            {
                new()
                {
                    Key = "Conn",
                    DisplayName = "Connection",
                    InputType = SetupFieldInputType.Text,
                    IsRequired = true,
                    CurrentValue = conn ?? "Data Source=app.db"
                }
            }
        });
    }

    public Task<SetupValidationResultModel> ValidateAndTestAsync(SetupExecutionContext context, CancellationToken cancellationToken = default)
    {
        var conn = context.GetString("Conn");
        if (string.Equals(conn, "INVALID", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(SetupValidationResultModel.FieldError("Conn", "Invalid connection"));
        }

        return Task.FromResult(SetupValidationResultModel.Success("Connected"));
    }

    public Task<SetupContributorApplyResult> ApplyAsync(SetupExecutionContext context, CancellationToken cancellationToken = default)
    {
        _tracker.AppliedFirstStepValues["Conn"] = context.GetRequiredString("Conn");
        return Task.FromResult(SetupContributorApplyResult.Success("DB applied", _tracker.TriggerReloadOnFirstStep));
    }
}
