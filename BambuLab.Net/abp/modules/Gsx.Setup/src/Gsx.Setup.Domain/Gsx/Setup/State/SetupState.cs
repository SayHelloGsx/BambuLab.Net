using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Guids;
using Volo.Abp.Timing;

namespace Gsx.Setup.State;

public sealed class SetupState : IHasConcurrencyStamp
{
    public bool IsInitialized { get; set; }

    public DateTime? InitializedAtUtc { get; set; }

    public DateTime? LastUpdatedAtUtc { get; set; }

    public string ConcurrencyStamp { get; set; } = string.Empty;

    public List<SetupCompletedStepRecord> CompletedSteps { get; set; } = new();

    public SetupState Clone()
    {
        return new SetupState
        {
            IsInitialized = IsInitialized,
            InitializedAtUtc = InitializedAtUtc,
            LastUpdatedAtUtc = LastUpdatedAtUtc,
            ConcurrencyStamp = ConcurrencyStamp,
            CompletedSteps = CompletedSteps
                .Select(x => new SetupCompletedStepRecord
                {
                    StepId = x.StepId,
                    CompletedAtUtc = x.CompletedAtUtc,
                    LastAppliedChannel = x.LastAppliedChannel
                })
                .ToList()
        };
    }

    public bool IsStepCompleted(string stepId)
    {
        return CompletedSteps.Any(x => string.Equals(x.StepId, stepId, StringComparison.OrdinalIgnoreCase));
    }

    public DateTime? GetStepCompletedAtUtc(string stepId)
    {
        return CompletedSteps
            .FirstOrDefault(x => string.Equals(x.StepId, stepId, StringComparison.OrdinalIgnoreCase))
            ?.CompletedAtUtc;
    }

    public void MarkStepCompleted(string stepId, DateTime nowUtc, SetupExecutionChannel channel)
    {
        var existing = CompletedSteps.FirstOrDefault(
            x => string.Equals(x.StepId, stepId, StringComparison.OrdinalIgnoreCase));

        if (existing == null)
        {
            CompletedSteps.Add(new SetupCompletedStepRecord
            {
                StepId = stepId,
                CompletedAtUtc = nowUtc,
                LastAppliedChannel = channel.ToString()
            });
        }
        else
        {
            existing.CompletedAtUtc = nowUtc;
            existing.LastAppliedChannel = channel.ToString();
        }

        LastUpdatedAtUtc = nowUtc;
    }

    public void MarkInitialized(DateTime nowUtc)
    {
        if (!IsInitialized)
        {
            IsInitialized = true;
            InitializedAtUtc = nowUtc;
        }

        LastUpdatedAtUtc = nowUtc;
    }
}
