using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Microsoft.Extensions.Localization;
using Volo.Abp;

namespace Gsx.Setup.Contributors;

public sealed class SetupDescribeContext
{
    public SetupDescribeContext(
        SetupExecutionChannel channel,
        bool isInitialized,
        IStringLocalizer defaultLocalizer,
        IServiceProvider serviceProvider)
    {
        Channel = channel;
        IsInitialized = isInitialized;
        DefaultLocalizer = defaultLocalizer;
        ServiceProvider = serviceProvider;
    }

    public SetupExecutionChannel Channel { get; }

    public bool IsInitialized { get; }

    public IStringLocalizer DefaultLocalizer { get; }

    public IServiceProvider ServiceProvider { get; }
}

public sealed class SetupExecutionContext
{
    public SetupExecutionContext(
        SetupExecutionChannel channel,
        bool isInitialized,
        string stepId,
        IReadOnlyDictionary<string, string?> values,
        IStringLocalizer defaultLocalizer,
        IServiceProvider serviceProvider)
    {
        Channel = channel;
        IsInitialized = isInitialized;
        StepId = stepId;
        Values = values;
        DefaultLocalizer = defaultLocalizer;
        ServiceProvider = serviceProvider;
    }

    public SetupExecutionChannel Channel { get; }

    public bool IsInitialized { get; }

    public string StepId { get; }

    public IReadOnlyDictionary<string, string?> Values { get; }

    public IStringLocalizer DefaultLocalizer { get; }

    public IServiceProvider ServiceProvider { get; }

    public bool ContainsKey(string key)
    {
        foreach (var kv in Values)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public string? GetString(string key)
    {
        foreach (var kv in Values)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return kv.Value;
            }
        }

        return null;
    }

    public string GetRequiredString(string key)
    {
        var value = GetString(key);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new BusinessException(SetupErrorCodes.ValidationFailed)
                .WithData("Reason", DefaultLocalizer["Validation:FieldRequired", key].Value);
        }

        return value;
    }

    public bool GetBoolean(string key, bool defaultValue = false)
    {
        var raw = GetString(key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }

        if (bool.TryParse(raw, out var parsed))
        {
            return parsed;
        }

        return raw is "1" or "yes" or "on";
    }

    public int GetInt32(string key, int defaultValue = 0)
    {
        var raw = GetString(key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return defaultValue;
        }

        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : defaultValue;
    }
}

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
