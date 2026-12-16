using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Contributors;
using Gsx.Setup.Localization;
using Gsx.Setup.Protocol;
using Gsx.Setup.State;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Services;

namespace Gsx.Setup;

public class SetupManager : DomainService
{
    private const string MutationLockKey = "Gsx.Setup:StateMutation";

    private readonly IEnumerable<ISetupStepContributor> _contributors;
    private readonly ISetupStateStore _stateStore;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly ISetupHostReloadCoordinator _reloadCoordinator;
    private readonly ISetupRuntimeDiagnostics _runtimeDiagnostics;
    private readonly IStringLocalizer<SetupResource> _localizer;
    private readonly IServiceProvider _serviceProvider;
    private readonly SetupOptions _options;

    public SetupManager(
        IEnumerable<ISetupStepContributor> contributors,
        ISetupStateStore stateStore,
        IAbpDistributedLock distributedLock,
        ISetupHostReloadCoordinator reloadCoordinator,
        ISetupRuntimeDiagnostics runtimeDiagnostics,
        IStringLocalizer<SetupResource> localizer,
        IServiceProvider serviceProvider,
        IOptions<SetupOptions> options)
    {
        _contributors = contributors;
        _stateStore = stateStore;
        _distributedLock = distributedLock;
        _reloadCoordinator = reloadCoordinator;
        _runtimeDiagnostics = runtimeDiagnostics;
        _localizer = localizer;
        _serviceProvider = serviceProvider;
        _options = options.Value;
    }

    public virtual async Task<SetupRuntimeStatusModel> GetStatusAsync(
        CancellationToken cancellationToken = default)
    {
        var state = await _stateStore.GetAsync(cancellationToken);
        return BuildStatusModel(state);
    }

    public virtual async Task<SetupSchemaSnapshotModel> GetSchemaAsync(
        SetupExecutionChannel channel,
        CancellationToken cancellationToken = default)
    {
        var state = await _stateStore.GetAsync(cancellationToken);
        EnforceChannelReadAccess(channel, state);

        var describeContext = new SetupDescribeContext(
            channel,
            state.IsInitialized,
            _localizer,
            _serviceProvider);

        var orderedContributors = GetOrderedContributors(channel, state.IsInitialized);
        var steps = new List<SetupStepDescriptorModel>(orderedContributors.Count);

        foreach (var contributor in orderedContributors)
        {
            var descriptor = await DescribeSanitizedAsync(contributor, describeContext, state, cancellationToken);
            steps.Add(descriptor);
        }

        return new SetupSchemaSnapshotModel
        {
            Status = BuildStatusModel(state),
            Steps = steps
        };
    }

    public virtual async Task<SetupValidationResultModel> ValidateStepAsync(
        SetupExecutionChannel channel,
        string stepId,
        IReadOnlyDictionary<string, string?>? rawValues,
        CancellationToken cancellationToken = default)
    {
        var state = await _stateStore.GetAsync(cancellationToken);
        EnforceChannelMutationAccess(channel, state);

        var contributor = ResolveContributorForChannel(stepId, channel, state.IsInitialized);
        var describeContext = new SetupDescribeContext(channel, state.IsInitialized, _localizer, _serviceProvider);
        var descriptor = await DescribeSanitizedAsync(contributor, describeContext, state, cancellationToken);

        var normalizedValues = NormalizeValuesForExecution(descriptor, rawValues, channel);
        var schemaCheck = ValidateFormalFieldRules(descriptor, normalizedValues);
        if (!schemaCheck.Succeeded)
        {
            return schemaCheck;
        }

        var executionContext = new SetupExecutionContext(
            channel,
            state.IsInitialized,
            contributor.StepId,
            normalizedValues,
            _localizer,
            _serviceProvider);

        return await contributor.ValidateAndTestAsync(executionContext, cancellationToken);
    }

    public virtual async Task<SetupStepExecutionResultModel> ApplyStepAsync(
        SetupExecutionChannel channel,
        string stepId,
        string concurrencyStamp,
        IReadOnlyDictionary<string, string?>? rawValues,
        bool completeSetupAfterApply = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(concurrencyStamp))
        {
            throw new BusinessException(SetupErrorCodes.ConcurrencyStampRequired);
        }

        await using var lockHandle = await _distributedLock.TryAcquireAsync(
            MutationLockKey,
            _options.StateLockTimeout,
            cancellationToken);

        if (lockHandle == null)
        {
            throw new BusinessException(SetupErrorCodes.StateMutationBusy);
        }

        var state = await _stateStore.GetAsync(cancellationToken);
        EnforceChannelMutationAccess(channel, state);

        var contributor = ResolveContributorForChannel(stepId, channel, state.IsInitialized);
        var describeContext = new SetupDescribeContext(channel, state.IsInitialized, _localizer, _serviceProvider);
        var descriptor = await DescribeSanitizedAsync(contributor, describeContext, state, cancellationToken);

        var normalizedValues = NormalizeValuesForExecution(descriptor, rawValues, channel);
        var schemaCheck = ValidateFormalFieldRules(descriptor, normalizedValues);
        if (!schemaCheck.Succeeded)
        {
            return new SetupStepExecutionResultModel
            {
                Succeeded = false,
                StepId = contributor.StepId,
                Message = schemaCheck.SummaryMessage,
                IsInitialized = state.IsInitialized,
                ConcurrencyStamp = state.ConcurrencyStamp,
                Issues = schemaCheck.Issues
            };
        }

        var executionContext = new SetupExecutionContext(
            channel,
            state.IsInitialized,
            contributor.StepId,
            normalizedValues,
            _localizer,
            _serviceProvider);

        var precheck = await contributor.ValidateAndTestAsync(executionContext, cancellationToken);
        if (!precheck.Succeeded)
        {
            return new SetupStepExecutionResultModel
            {
                Succeeded = false,
                StepId = contributor.StepId,
                Message = precheck.SummaryMessage,
                IsInitialized = state.IsInitialized,
                ConcurrencyStamp = state.ConcurrencyStamp,
                Issues = precheck.Issues
            };
        }

        var applyResult = await contributor.ApplyAsync(executionContext, cancellationToken);
        if (!applyResult.Succeeded)
        {
            return new SetupStepExecutionResultModel
            {
                Succeeded = false,
                StepId = contributor.StepId,
                Message = applyResult.Message,
                IsInitialized = state.IsInitialized,
                ConcurrencyStamp = state.ConcurrencyStamp,
                Issues = applyResult.Issues
            };
        }

        var nowUtc = Clock.Now.ToUniversalTime();
        state.MarkStepCompleted(contributor.StepId, nowUtc, channel);

        if (completeSetupAfterApply)
        {
            EnsureAllRequiredStepsCompleted(state, channel);
            state.MarkInitialized(nowUtc);
        }

        var persistedState = await _stateStore.SaveAsync(state, concurrencyStamp, cancellationToken);

        if (applyResult.RequiresHostReload)
        {
            _reloadCoordinator.RequestReload($"Setup step '{contributor.StepId}' applied via {channel}.");
        }

        return new SetupStepExecutionResultModel
        {
            Succeeded = true,
            StepId = contributor.StepId,
            Message = applyResult.Message,
            RequiresHostReload = applyResult.RequiresHostReload,
            IsInitialized = persistedState.IsInitialized,
            ConcurrencyStamp = persistedState.ConcurrencyStamp
        };
    }

    public virtual async Task<SetupRuntimeStatusModel> CompleteSetupAsync(
        SetupExecutionChannel channel,
        string concurrencyStamp,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(concurrencyStamp))
        {
            throw new BusinessException(SetupErrorCodes.ConcurrencyStampRequired);
        }

        await using var lockHandle = await _distributedLock.TryAcquireAsync(
            MutationLockKey,
            _options.StateLockTimeout,
            cancellationToken);

        if (lockHandle == null)
        {
            throw new BusinessException(SetupErrorCodes.StateMutationBusy);
        }

        var state = await _stateStore.GetAsync(cancellationToken);
        EnforceChannelMutationAccess(channel, state);
        EnsureAllRequiredStepsCompleted(state, channel);

        state.MarkInitialized(Clock.Now.ToUniversalTime());
        var persistedState = await _stateStore.SaveAsync(state, concurrencyStamp, cancellationToken);
        return BuildStatusModel(persistedState);
    }

    protected virtual void EnforceChannelReadAccess(SetupExecutionChannel channel, SetupState state)
    {
        if (channel == SetupExecutionChannel.WebWizard)
        {
            if (!_options.EnableWebWizard || state.IsInitialized)
            {
                throw new BusinessException(SetupErrorCodes.AlreadyInitializedWebLocked);
            }
        }
    }

    protected virtual void EnforceChannelMutationAccess(SetupExecutionChannel channel, SetupState state)
    {
        if (channel == SetupExecutionChannel.WebWizard)
        {
            if (!_options.EnableWebWizard || state.IsInitialized)
            {
                throw new BusinessException(SetupErrorCodes.AlreadyInitializedWebLocked);
            }
        }
    }

    protected virtual IEnumerable<ISetupStepContributor> GetDistinctContributors()
    {
        return _contributors
            .GroupBy(c => c.StepId, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.Last());
    }

    protected virtual List<ISetupStepContributor> GetOrderedContributors(
        SetupExecutionChannel channel,
        bool isInitialized)
    {
        return GetDistinctContributors()
            .Where(c => channel == SetupExecutionChannel.WebWizard
                ? c.AllowWebSetup
                : (!isInitialized || c.AllowCliReconfigure))
            .OrderBy(c => c.Order)
            .ThenBy(c => c.StepId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    protected virtual ISetupStepContributor ResolveContributorForChannel(
        string stepId,
        SetupExecutionChannel channel,
        bool isInitialized)
    {
        var contributor = GetDistinctContributors().FirstOrDefault(
            c => string.Equals(c.StepId, stepId, StringComparison.OrdinalIgnoreCase));

        if (contributor == null)
        {
            throw new BusinessException(SetupErrorCodes.StepNotFound)
                .WithData("StepId", stepId);
        }

        if (channel == SetupExecutionChannel.WebWizard && !contributor.AllowWebSetup)
        {
            throw new BusinessException(SetupErrorCodes.StepNotAllowedOnChannel)
                .WithData("StepId", contributor.StepId);
        }

        if (channel == SetupExecutionChannel.LocalCli && isInitialized && !contributor.AllowCliReconfigure)
        {
            throw new BusinessException(SetupErrorCodes.StepNotAllowedOnChannel)
                .WithData("StepId", contributor.StepId);
        }

        return contributor;
    }

    protected virtual void EnsureAllRequiredStepsCompleted(SetupState state, SetupExecutionChannel channel)
    {
        var missing = GetDistinctContributors()
            .Where(c => c.IsRequired && (channel != SetupExecutionChannel.WebWizard || c.AllowWebSetup))
            .OrderBy(c => c.Order)
            .Where(c => !state.IsStepCompleted(c.StepId))
            .Select(c => c.StepId)
            .ToList();

        if (missing.Count > 0)
        {
            throw new BusinessException(SetupErrorCodes.RequiredStepsIncomplete)
                .WithData("Steps", string.Join(", ", missing));
        }
    }

    protected virtual async Task<SetupStepDescriptorModel> DescribeSanitizedAsync(
        ISetupStepContributor contributor,
        SetupDescribeContext context,
        SetupState state,
        CancellationToken cancellationToken)
    {
        var descriptor = await contributor.DescribeAsync(context, cancellationToken);
        descriptor.StepId = contributor.StepId;
        descriptor.Order = contributor.Order;
        descriptor.IsRequired = contributor.IsRequired;
        descriptor.AllowWebSetup = contributor.AllowWebSetup;
        descriptor.AllowCliReconfigure = contributor.AllowCliReconfigure;
        descriptor.IsCompleted = state.IsStepCompleted(contributor.StepId);
        descriptor.CompletedAtUtc = state.GetStepCompletedAtUtc(contributor.StepId);

        foreach (var field in descriptor.Fields)
        {
            if (field.InputType == SetupFieldInputType.Password)
            {
                field.IsSecret = true;
            }

            if (field.IsSecret)
            {
                // Never expose secret values across any transport boundary.
                field.CurrentValue = null;
                field.DefaultValue = null;
            }
        }

        return descriptor;
    }

    protected virtual Dictionary<string, string?> NormalizeValuesForExecution(
        SetupStepDescriptorModel descriptor,
        IReadOnlyDictionary<string, string?>? rawValues,
        SetupExecutionChannel channel)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (rawValues != null)
        {
            foreach (var kv in rawValues)
            {
                result[kv.Key] = kv.Value;
            }
        }

        foreach (var field in descriptor.Fields)
        {
            var explicitlyProvided = result.ContainsKey(field.Key);
            if (!explicitlyProvided && !field.IsSecret)
            {
                if (channel == SetupExecutionChannel.LocalCli)
                {
                    result[field.Key] = field.CurrentValue ?? field.DefaultValue;
                }
                else if (field.DefaultValue != null)
                {
                    result[field.Key] = field.DefaultValue;
                }
            }
        }

        return result;
    }

    protected virtual SetupValidationResultModel ValidateFormalFieldRules(
        SetupStepDescriptorModel descriptor,
        IReadOnlyDictionary<string, string?> values)
    {
        var issues = new List<SetupValidationIssueModel>();

        foreach (var field in descriptor.Fields)
        {
            if (field.Visibility != null && !field.Visibility.IsSatisfied(values))
            {
                continue;
            }

            values.TryGetValue(field.Key, out var value);

            if (string.IsNullOrWhiteSpace(value))
            {
                if (field.IsRequired && !(field.IsSecret && field.HasExistingValue))
                {
                    issues.Add(new SetupValidationIssueModel
                    {
                        FieldKey = field.Key,
                        Code = "Required",
                        Message = _localizer["Validation:FieldRequired", field.DisplayName].Value
                    });
                }

                continue;
            }

            if (field.MinLength.HasValue && value.Length < field.MinLength.Value)
            {
                issues.Add(new SetupValidationIssueModel
                {
                    FieldKey = field.Key,
                    Code = "MinLength",
                    Message = _localizer["Validation:FieldMinLength", field.DisplayName, field.MinLength.Value].Value
                });
            }

            if (field.MaxLength.HasValue && value.Length > field.MaxLength.Value)
            {
                issues.Add(new SetupValidationIssueModel
                {
                    FieldKey = field.Key,
                    Code = "MaxLength",
                    Message = _localizer["Validation:FieldMaxLength", field.DisplayName, field.MaxLength.Value].Value
                });
            }

            if (field.InputType == SetupFieldInputType.Number &&
                !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            {
                issues.Add(new SetupValidationIssueModel
                {
                    FieldKey = field.Key,
                    Code = "InvalidNumber",
                    Message = _localizer["Validation:FieldInvalidNumber", field.DisplayName].Value
                });
            }

            if (field.InputType == SetupFieldInputType.Select && field.Options.Count > 0)
            {
                var allowed = field.Options.Any(
                    o => string.Equals(o.Value, value, StringComparison.OrdinalIgnoreCase));
                if (!allowed)
                {
                    issues.Add(new SetupValidationIssueModel
                    {
                        FieldKey = field.Key,
                        Code = "InvalidOption",
                        Message = _localizer["Validation:FieldInvalidOption", field.DisplayName].Value
                    });
                }
            }
            else if (field.InputType == SetupFieldInputType.MultiSelect && field.Options.Count > 0)
            {
                var tokens = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var allAllowed = tokens.All(t =>
                    field.Options.Any(o => string.Equals(o.Value, t, StringComparison.OrdinalIgnoreCase)));
                if (!allAllowed)
                {
                    issues.Add(new SetupValidationIssueModel
                    {
                        FieldKey = field.Key,
                        Code = "InvalidOption",
                        Message = _localizer["Validation:FieldInvalidOption", field.DisplayName].Value
                    });
                }
            }

            if (!string.IsNullOrWhiteSpace(field.RegexPattern))
            {
                var matched = Regex.IsMatch(value, field.RegexPattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
                if (!matched)
                {
                    issues.Add(new SetupValidationIssueModel
                    {
                        FieldKey = field.Key,
                        Code = "InvalidRegex",
                        Message = !string.IsNullOrWhiteSpace(field.RegexErrorMessage)
                            ? field.RegexErrorMessage!
                            : _localizer["Validation:FieldInvalidRegex", field.DisplayName].Value
                    });
                }
            }
        }

        if (issues.Count > 0)
        {
            return SetupValidationResultModel.Failure(issues[0].Message, issues);
        }

        return SetupValidationResultModel.Success(_localizer["Validation:Passed"].Value);
    }

    protected virtual SetupRuntimeStatusModel BuildStatusModel(SetupState state)
    {
        return new SetupRuntimeStatusModel
        {
            IsInitialized = state.IsInitialized,
            InitializedAtUtc = state.InitializedAtUtc,
            LastUpdatedAtUtc = state.LastUpdatedAtUtc,
            ConcurrencyStamp = state.ConcurrencyStamp,
            IsDegradedSafeMode = _runtimeDiagnostics.IsDegradedSafeMode,
            SafeModeReason = _runtimeDiagnostics.SafeModeReason,
            ApplicationName = _options.ApplicationName,
            HostProcessId = Environment.ProcessId,
            PendingHostReload = _reloadCoordinator.IsReloadPending
        };
    }
}
