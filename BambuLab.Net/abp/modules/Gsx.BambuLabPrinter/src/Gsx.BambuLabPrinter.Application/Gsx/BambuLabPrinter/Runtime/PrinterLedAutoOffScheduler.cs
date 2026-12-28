using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk;
using BambuLab.Sdk.Models;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Settings;
using Volo.Abp.Uow;

namespace Gsx.BambuLabPrinter.Runtime;

public class PrinterLedAutoOffScheduler : IPrinterLedAutoOffScheduler, ISingletonDependency
{
    private sealed class PendingLedOffEntry
    {
        public required string Key { get; init; }
        public required Guid? TenantId { get; init; }
        public required Guid DeviceId { get; init; }
        public required string Serial { get; init; }
        public required CancellationTokenSource Cts { get; init; }
        public Task ExecutionTask { get; set; } = Task.CompletedTask;
    }

    private readonly ConcurrentDictionary<string, PendingLedOffEntry> _pending = new(StringComparer.Ordinal);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IPrinterSessionManager _sessionManager;
    private readonly ICurrentTenant _currentTenant;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PrinterLedAutoOffScheduler> _logger;

    public PrinterLedAutoOffScheduler(
        IServiceScopeFactory scopeFactory,
        IPrinterSessionManager sessionManager,
        ICurrentTenant currentTenant,
        TimeProvider timeProvider,
        ILogger<PrinterLedAutoOffScheduler> logger)
    {
        _scopeFactory = scopeFactory;
        _sessionManager = sessionManager;
        _currentTenant = currentTenant;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    private static string BuildKey(Guid? tenantId, Guid deviceId) =>
        $"{tenantId?.ToString("N") ?? "host"}:{deviceId:N}";

    public bool HasPendingTurnOff(Guid? tenantId, Guid deviceId) =>
        _pending.ContainsKey(BuildKey(tenantId, deviceId));

    public async Task ScheduleOnJobFinishedAsync(
        Guid? tenantId,
        Guid deviceId,
        string serial,
        CancellationToken cancellationToken = default)
    {
        var (isEnabled, delayMinutes) = await ReadAutoOffSettingsAsync(tenantId);
        if (!isEnabled)
        {
            CancelDevicePending(tenantId, deviceId);
            return;
        }

        // Replace any previously scheduled timer for the same printer
        CancelDevicePending(tenantId, deviceId);

        if (delayMinutes <= 0)
        {
            await ExecuteTurnOffIfEligibleAsync(tenantId, deviceId, serial, cancellationToken);
            return;
        }

        var key = BuildKey(tenantId, deviceId);
        var entry = new PendingLedOffEntry
        {
            Key = key,
            TenantId = tenantId,
            DeviceId = deviceId,
            Serial = serial,
            Cts = new CancellationTokenSource()
        };

        if (_pending.TryRemove(key, out var previous))
        {
            CancelEntry(previous);
        }

        _pending[key] = entry;
        entry.ExecutionTask = RunDelayedTurnOffAsync(entry, TimeSpan.FromMinutes(delayMinutes));

        _logger.LogInformation(
            "Scheduled automatic chamber LED turn-off for printer {Serial} ({DeviceId}) in {DelayMinutes} minute(s).",
            serial,
            deviceId,
            delayMinutes);
    }

    public void CancelDevicePending(Guid? tenantId, Guid deviceId)
    {
        var key = BuildKey(tenantId, deviceId);
        if (_pending.TryRemove(key, out var entry))
        {
            CancelEntry(entry);
            _logger.LogDebug(
                "Cancelled pending automatic chamber LED turn-off for printer {Serial} ({DeviceId}).",
                entry.Serial,
                entry.DeviceId);
        }
    }

    public async Task CancelTenantPendingAsync(Guid? tenantId)
    {
        var matching = _pending
            .Where(kvp => kvp.Value.TenantId == tenantId)
            .Select(kvp => kvp.Key)
            .ToList();

        var tasks = new List<Task>(matching.Count);
        foreach (var key in matching)
        {
            if (_pending.TryRemove(key, out var entry))
            {
                CancelEntry(entry);
                tasks.Add(entry.ExecutionTask);
            }
        }

        if (tasks.Count > 0)
        {
            await SafeWhenAllAsync(tasks);
        }
    }

    public async Task CancelAllAsync()
    {
        var keys = _pending.Keys.ToArray();
        var tasks = new List<Task>(keys.Length);
        foreach (var key in keys)
        {
            if (_pending.TryRemove(key, out var entry))
            {
                CancelEntry(entry);
                tasks.Add(entry.ExecutionTask);
            }
        }

        if (tasks.Count > 0)
        {
            await SafeWhenAllAsync(tasks);
        }
    }

    public async Task WaitForPendingTasksAsync(CancellationToken cancellationToken = default)
    {
        var tasks = _pending.Values.Select(v => v.ExecutionTask).ToArray();
        if (tasks.Length == 0)
        {
            return;
        }

        await Task.WhenAll(tasks).WaitAsync(cancellationToken);
    }

    private async Task RunDelayedTurnOffAsync(PendingLedOffEntry entry, TimeSpan delay)
    {
        try
        {
            await Task.Delay(delay, _timeProvider, entry.Cts.Token);

            var (stillEnabled, _) = await ReadAutoOffSettingsAsync(entry.TenantId);
            if (!stillEnabled)
            {
                _logger.LogDebug(
                    "Skipping automatic chamber LED turn-off for printer {Serial} ({DeviceId}): setting was disabled during delay.",
                    entry.Serial,
                    entry.DeviceId);
                return;
            }

            await ExecuteTurnOffIfEligibleAsync(entry.TenantId, entry.DeviceId, entry.Serial, entry.Cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Expected when a new print job starts, setting is disabled, or application shuts down
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to execute automatic chamber LED turn-off for printer {Serial} ({DeviceId}).",
                entry.Serial,
                entry.DeviceId);
        }
        finally
        {
            ((ICollection<KeyValuePair<string, PendingLedOffEntry>>)_pending).Remove(
                new KeyValuePair<string, PendingLedOffEntry>(entry.Key, entry));
            entry.Cts.Dispose();
        }
    }

    private async Task ExecuteTurnOffIfEligibleAsync(
        Guid? tenantId,
        Guid deviceId,
        string serial,
        CancellationToken cancellationToken)
    {
        try
        {
            var printer = _sessionManager.TryGetActiveClient(tenantId, deviceId);
            if (printer == null || !printer.IsMqttConnected)
            {
                using var scope = _scopeFactory.CreateScope();
                using var tenantScope = _currentTenant.Change(tenantId);
                var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
                var deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();

                Device? device;
                using (var uow = uowManager.Begin(requiresNew: true, isTransactional: false))
                {
                    device = await deviceRepo.FindAsync(deviceId, includeDetails: false, cancellationToken: cancellationToken);
                    await uow.CompleteAsync(cancellationToken);
                }

                if (device == null || !device.IsEnabled)
                {
                    return;
                }

                printer = await _sessionManager.GetOrConnectAsync(device, cancellationToken);
            }

            var currentState = printer.CurrentState.PrintJob.GcodeState;
            if (currentState is GcodeStateEnum.PREPARE or GcodeStateEnum.RUNNING or GcodeStateEnum.PAUSE)
            {
                _logger.LogDebug(
                    "Skipping automatic chamber LED turn-off for printer {Serial} ({DeviceId}): printer is currently active ({GcodeState}).",
                    serial,
                    deviceId,
                    currentState);
                return;
            }

            await printer.SetChamberLightAsync(false, cancellationToken);
            _logger.LogInformation(
                "Automatically turned off chamber LED for printer {Serial} ({DeviceId}).",
                serial,
                deviceId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancelled before command dispatch
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to turn off chamber LED automatically for printer {Serial} ({DeviceId}).",
                serial,
                deviceId);
        }
    }

    private async Task<(bool IsEnabled, int DelayMinutes)> ReadAutoOffSettingsAsync(Guid? tenantId)
    {
        using var scope = _scopeFactory.CreateScope();
        using var tenantScope = _currentTenant.Change(tenantId);
        var settingProvider = scope.ServiceProvider.GetRequiredService<ISettingProvider>();

        var isEnabled = await settingProvider.GetAsync(
            BambuLabPrinterSettings.AutoTurnOffLedAfterFinish,
            BambuLabPrinterSettingConsts.DefaultAutoTurnOffLedAfterFinish);

        if (!isEnabled)
        {
            return (false, 0);
        }

        var rawDelay = await settingProvider.GetAsync(
            BambuLabPrinterSettings.AutoTurnOffLedDelayMinutes,
            BambuLabPrinterSettingConsts.DefaultAutoTurnOffLedDelayMinutes);

        var clampedDelay = Math.Clamp(
            rawDelay,
            BambuLabPrinterSettingConsts.MinAutoTurnOffLedDelayMinutes,
            BambuLabPrinterSettingConsts.MaxAutoTurnOffLedDelayMinutes);

        return (true, clampedDelay);
    }

    private static void CancelEntry(PendingLedOffEntry entry)
    {
        try
        {
            entry.Cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed by finishing background task
        }
    }

    private static async Task SafeWhenAllAsync(IEnumerable<Task> tasks)
    {
        try
        {
            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException)
        {
            // Expected on cancellation
        }
    }
}
