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

public class FakeSecondStepContributor : ISetupStepContributor
{
    private readonly FakeStepTracker _tracker;

    public FakeSecondStepContributor(FakeStepTracker tracker)
    {
        _tracker = tracker;
    }

    public string StepId => "step-admin";
    public int Order => 200;

    public Task<SetupStepDescriptorModel> DescribeAsync(SetupDescribeContext context, CancellationToken cancellationToken = default)
    {
        _tracker.AppliedSecondStepValues.TryGetValue("AdminUser", out var currentAdmin);
        var hasSecret = _tracker.AppliedSecondStepValues.ContainsKey("AdminSecret");

        return Task.FromResult(new SetupStepDescriptorModel
        {
            Title = "Admin Step",
            Fields = new List<SetupFieldDescriptorModel>
            {
                new()
                {
                    Key = "AdminUser",
                    DisplayName = "Admin User",
                    InputType = SetupFieldInputType.Text,
                    IsRequired = true,
                    MinLength = 3,
                    CurrentValue = currentAdmin,
                    DefaultValue = "admin"
                },
                new()
                {
                    Key = "AdminSecret",
                    DisplayName = "Admin Secret",
                    InputType = SetupFieldInputType.Password,
                    IsRequired = true,
                    IsSecret = true,
                    HasExistingValue = hasSecret,
                    // Intentionally populate CurrentValue to verify SetupManager scrubs leaked secrets!
                    CurrentValue = "SHOULD_NEVER_LEAK"
                },
                new()
                {
                    Key = "Mode",
                    DisplayName = "Auth Mode",
                    InputType = SetupFieldInputType.Select,
                    IsRequired = true,
                    DefaultValue = "local",
                    Options = new List<SetupFieldOptionModel>
                    {
                        new() { Value = "local", Label = "Local" },
                        new() { Value = "ldap", Label = "LDAP" }
                    }
                },
                new()
                {
                    Key = "LdapHost",
                    DisplayName = "LDAP Host",
                    InputType = SetupFieldInputType.Text,
                    IsRequired = true,
                    Visibility = new SetupFieldVisibilityCondition
                    {
                        DependsOnFieldKey = "Mode",
                        AllowedValues = new List<string> { "ldap" }
                    }
                }
            }
        });
    }

    public Task<SetupValidationResultModel> ValidateAndTestAsync(SetupExecutionContext context, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(SetupValidationResultModel.Success("OK"));
    }

    public Task<SetupContributorApplyResult> ApplyAsync(SetupExecutionContext context, CancellationToken cancellationToken = default)
    {
        foreach (var kv in context.Values)
        {
            if (kv.Value != null)
            {
                _tracker.AppliedSecondStepValues[kv.Key] = kv.Value;
            }
        }

        return Task.FromResult(SetupContributorApplyResult.Success("Admin updated"));
    }
}
