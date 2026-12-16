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

public sealed class SetupCompletedStepRecord
{
    public string StepId { get; set; } = string.Empty;

    public DateTime CompletedAtUtc { get; set; }

    public string LastAppliedChannel { get; set; } = string.Empty;
}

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

public interface ISetupStateStore
{
    Task<SetupState> GetAsync(CancellationToken cancellationToken = default);

    Task<SetupState> SaveAsync(
        SetupState state,
        string expectedConcurrencyStamp,
        CancellationToken cancellationToken = default);
}

public class JsonFileSetupStateStore : ISetupStateStore, ISingletonDependency
{
    private const string InitialConcurrencyStamp = "00000000000000000000000000000000";

    private readonly ISetupDataDirectoryResolver _directoryResolver;
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private SetupState? _cachedState;
    private DateTime _cachedFileWriteTimeUtc;
    private string? _cachedFilePath;

    public JsonFileSetupStateStore(
        ISetupDataDirectoryResolver directoryResolver,
        IGuidGenerator guidGenerator,
        IClock clock)
    {
        _directoryResolver = directoryResolver;
        _guidGenerator = guidGenerator;
        _clock = clock;
    }

    protected virtual string GetStateFilePath()
    {
        return Path.Combine(_directoryResolver.GetDataDirectory(), SetupConsts.StateFileName);
    }

    public virtual async Task<SetupState> GetAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var state = await LoadCoreAsync(cancellationToken);
            return state.Clone();
        }
        finally
        {
            _gate.Release();
        }
    }

    public virtual async Task<SetupState> SaveAsync(
        SetupState state,
        string expectedConcurrencyStamp,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var current = await LoadCoreAsync(cancellationToken);
            if (!string.Equals(current.ConcurrencyStamp, expectedConcurrencyStamp, StringComparison.Ordinal))
            {
                throw new AbpDbConcurrencyException(
                    "The setup state was modified by another operation. Refresh and try again.");
            }

            var toPersist = state.Clone();
            toPersist.ConcurrencyStamp = _guidGenerator.Create().ToString("N");
            toPersist.LastUpdatedAtUtc ??= _clock.Now.ToUniversalTime();

            var dir = _directoryResolver.EnsureDataDirectoryExists();
            var targetPath = Path.Combine(dir, SetupConsts.StateFileName);
            var tempPath = Path.Combine(dir, $"{SetupConsts.StateFileName}.{_guidGenerator.Create():N}.tmp");

            var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(toPersist, SetupJsonSerializer.IndentedOptions);
            await File.WriteAllBytesAsync(tempPath, jsonBytes, cancellationToken);
            TryRestrictUnixFilePermissions(tempPath);
            File.Move(tempPath, targetPath, overwrite: true);

            _cachedFilePath = targetPath;
            _cachedFileWriteTimeUtc = File.GetLastWriteTimeUtc(targetPath);
            _cachedState = toPersist.Clone();

            return toPersist.Clone();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<SetupState> LoadCoreAsync(CancellationToken cancellationToken)
    {
        var path = GetStateFilePath();
        if (!File.Exists(path))
        {
            var emptyState = new SetupState
            {
                IsInitialized = false,
                ConcurrencyStamp = InitialConcurrencyStamp
            };
            _cachedFilePath = path;
            _cachedFileWriteTimeUtc = DateTime.MinValue;
            _cachedState = emptyState;
            return emptyState;
        }

        var lastWriteUtc = File.GetLastWriteTimeUtc(path);
        if (_cachedState != null &&
            string.Equals(_cachedFilePath, path, StringComparison.OrdinalIgnoreCase) &&
            lastWriteUtc == _cachedFileWriteTimeUtc)
        {
            return _cachedState;
        }

        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        var loaded = JsonSerializer.Deserialize<SetupState>(bytes, SetupJsonSerializer.Options)
            ?? new SetupState();

        if (string.IsNullOrWhiteSpace(loaded.ConcurrencyStamp))
        {
            loaded.ConcurrencyStamp = InitialConcurrencyStamp;
        }

        _cachedFilePath = path;
        _cachedFileWriteTimeUtc = lastWriteUtc;
        _cachedState = loaded;
        return loaded;
    }

    private static void TryRestrictUnixFilePermissions(string filePath)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(filePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch
        {
            // Ignore filesystems that do not support POSIX chmod.
        }
    }
}
