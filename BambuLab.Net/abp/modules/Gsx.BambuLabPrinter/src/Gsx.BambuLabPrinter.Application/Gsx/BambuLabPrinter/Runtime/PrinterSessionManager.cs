using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk;
using BambuLab.Sdk.Http;
using BambuLab.Sdk.Models;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Events;
using Gsx.BambuLabPrinter.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Threading;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Gsx.BambuLabPrinter.Runtime;

public class PrinterSessionManager : IPrinterSessionManager, ISingletonDependency
{
    private sealed class ManagedSession
    {
        public required Guid? TenantId { get; init; }
        public required Guid DeviceId { get; init; }
        public required Guid OwnerId { get; init; }
        public required Guid? AccountId { get; init; }
        public required string Serial { get; init; }
        public required string DeviceName { get; set; }
        public required PrinterConnectionMode ConnectionMode { get; set; }
        public required bool IsPersistentAutoConnect { get; set; }
        public required IPrinter Printer { get; init; }
        public DateTime LastAccessedAtUtc { get; set; }
        public BambuSessionState State { get; set; } = BambuSessionState.Disconnected;
        public GcodeStateEnum LastPublishedGcodeState { get; set; } = GcodeStateEnum.UNKNOWN;
        public bool OnlineBaselineLocked { get; set; }
        public bool? LastKnownOnlineState { get; set; }
        public HashSet<string> ActiveFaultCodes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public object ProgressSync { get; } = new();
        public bool ProgressBaselineInitialized { get; set; }
        public GcodeStateEnum LastObservedProgressGcodeState { get; set; } = GcodeStateEnum.UNKNOWN;
        public string? ActiveProgressJobKey { get; set; }
        public int LastProgressPercent { get; set; }
        public int? CarryOverPercentOnReset { get; set; }
    }

    private readonly ConcurrentDictionary<string, ManagedSession> _sessions = new();
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IAbpDistributedLock _distributedLock;
    private readonly IDistributedCache<PrinterTelemetryCacheItem, string> _telemetryCache;
    private readonly IDistributedEventBus _distributedEventBus;
    private readonly ICurrentTenant _currentTenant;
    private readonly IClock _clock;
    private readonly IOptions<BambuLabPrinterOptions> _options;
    private readonly ILogger<PrinterSessionManager> _logger;

    public PrinterSessionManager(
        IServiceScopeFactory scopeFactory,
        IAbpDistributedLock distributedLock,
        IDistributedCache<PrinterTelemetryCacheItem, string> telemetryCache,
        IDistributedEventBus distributedEventBus,
        ICurrentTenant currentTenant,
        IClock clock,
        IOptions<BambuLabPrinterOptions> options,
        ILogger<PrinterSessionManager> logger)
    {
        _scopeFactory = scopeFactory;
        _distributedLock = distributedLock;
        _telemetryCache = telemetryCache;
        _distributedEventBus = distributedEventBus;
        _currentTenant = currentTenant;
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    private static string BuildSessionKey(Guid? tenantId, Guid deviceId) =>
        $"{tenantId?.ToString("N") ?? "host"}:{deviceId:N}";

    public IPrinter? TryGetActiveClient(Guid? tenantId, Guid deviceId)
    {
        if (_sessions.TryGetValue(BuildSessionKey(tenantId, deviceId), out var session))
        {
            session.LastAccessedAtUtc = _clock.Now.ToUniversalTime();
            return session.Printer;
        }

        return null;
    }

    public BambuSessionState GetSessionState(Guid? tenantId, Guid deviceId)
    {
        if (_sessions.TryGetValue(BuildSessionKey(tenantId, deviceId), out var session))
        {
            return session.Printer.IsMqttConnected ? BambuSessionState.Connected : session.State;
        }

        return BambuSessionState.Disconnected;
    }

    public async Task<IPrinter> GetOrConnectAsync(Device device, CancellationToken cancellationToken = default)
    {
        var key = BuildSessionKey(device.TenantId, device.Id);
        if (_sessions.TryGetValue(key, out var existing))
        {
            existing.DeviceName = device.Name;
            existing.ConnectionMode = device.ConnectionMode;
            existing.IsPersistentAutoConnect = device.AutoConnect;
            existing.LastAccessedAtUtc = _clock.Now.ToUniversalTime();
            if (!existing.Printer.IsMqttConnected)
            {
                existing.State = BambuSessionState.Connecting;
                await existing.Printer.ConnectAsync(cancellationToken);
                existing.State = existing.Printer.IsMqttConnected ? BambuSessionState.Connected : BambuSessionState.Disconnected;
            }
            return existing.Printer;
        }

        await using var lockHandle = await _distributedLock.TryAcquireAsync($"bambulab:session:{key}", TimeSpan.FromSeconds(15), cancellationToken);
        if (lockHandle == null)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.CloudAccountRequired)
                .WithData("Reason", "Another connection attempt is already in progress for this printer.");
        }

        if (_sessions.TryGetValue(key, out existing))
        {
            existing.LastAccessedAtUtc = _clock.Now.ToUniversalTime();
            return existing.Printer;
        }

        using var scope = _scopeFactory.CreateScope();
        using var tenantScope = _currentTenant.Change(device.TenantId);

        var protector = scope.ServiceProvider.GetRequiredService<IBambuCredentialProtector>();
        var printerFactory = scope.ServiceProvider.GetRequiredService<IBambuPrinterClientFactory>();
        var options = await BuildPrinterOptionsAsync(scope.ServiceProvider, protector, device, cancellationToken);

        var printer = printerFactory.Create(options);
        var managed = new ManagedSession
        {
            TenantId = device.TenantId,
            DeviceId = device.Id,
            OwnerId = device.OwnerId,
            AccountId = device.AccountId,
            Serial = device.Serial,
            DeviceName = device.Name,
            ConnectionMode = device.ConnectionMode,
            IsPersistentAutoConnect = device.AutoConnect,
            Printer = printer,
            LastAccessedAtUtc = _clock.Now.ToUniversalTime(),
            State = BambuSessionState.Connecting
        };

        printer.OnStateChanged += snapshot => HandleStateChangedAsync(managed, snapshot);
        printer.OnPrintStatusChanged += (stage, gcodeState) => HandlePrintStatusChangedAsync(managed, stage, gcodeState);
        printer.OnHmsErrorsChanged += errors => HandleHmsErrorsChangedAsync(managed, errors);
        printer.OnPrinterOnlineStateChanged += isOnline => HandlePrinterOnlineStateChangedAsync(managed, isOnline);
        printer.OnConnectionStateChanged += connected =>
        {
            managed.State = connected ? BambuSessionState.Connected : BambuSessionState.Disconnected;
            return Task.CompletedTask;
        };

        _sessions[key] = managed;
        try
        {
            await printer.ConnectAsync(cancellationToken);
            if (!printer.IsPrinterOnline)
            {
                await printer.WaitForPrinterReportAsync(TimeSpan.FromMilliseconds(1200), cancellationToken);
            }

            managed.State = printer.IsMqttConnected ? BambuSessionState.Connected : BambuSessionState.Disconnected;
            if (printer.CurrentState.PrintJob.GcodeState != GcodeStateEnum.UNKNOWN &&
                managed.LastPublishedGcodeState == GcodeStateEnum.UNKNOWN)
            {
                managed.LastPublishedGcodeState = printer.CurrentState.PrintJob.GcodeState;
            }

            foreach (var hms in printer.CurrentState.Health.HmsErrors)
            {
                if (!string.IsNullOrWhiteSpace(hms.FormattedCode))
                {
                    managed.ActiveFaultCodes.Add(hms.FormattedCode);
                }
            }

            managed.LastKnownOnlineState = printer.IsPrinterOnline;
            managed.OnlineBaselineLocked = true;
            SeedProgressBaseline(managed, printer.CurrentState);

            await CacheSnapshotAsync(managed, printer.CurrentState);
            return printer;
        }
        catch (Exception ex)
        {
            managed.State = BambuSessionState.Faulted;
            _sessions.TryRemove(key, out _);
            await printer.DisposeAsync();
            _logger.LogWarning(ex, "Failed to establish Bambu MQTT session for printer {Serial} ({DeviceId}).", device.Serial, device.Id);
            throw;
        }
    }

    public async Task<PrinterTelemetryDto> GetLatestTelemetryAsync(
        Device device,
        bool connectIfIdle = false,
        CancellationToken cancellationToken = default)
    {
        var key = BuildSessionKey(device.TenantId, device.Id);
        if (_sessions.TryGetValue(key, out var active))
        {
            active.LastAccessedAtUtc = _clock.Now.ToUniversalTime();
            return MapSnapshotToDto(device, active.Printer, active.State, active.Printer.CurrentState);
        }

        if (connectIfIdle && device.IsEnabled)
        {
            var printer = await GetOrConnectAsync(device, cancellationToken);
            await printer.WaitForPrinterReportAsync(TimeSpan.FromMilliseconds(1200), cancellationToken);
            var state = GetSessionState(device.TenantId, device.Id);
            return MapSnapshotToDto(device, printer, state, printer.CurrentState);
        }

        using (_currentTenant.Change(device.TenantId))
        {
            var cached = await _telemetryCache.GetAsync(device.Id.ToString("N"), token: cancellationToken);
            if (cached != null)
            {
                var detectedModel = PrinterModelDetector.Detect(device.Serial, device.ModelName, device.ProductName);
                cached.Telemetry.SessionState = BambuSessionState.Disconnected;
                cached.Telemetry.IsMqttConnected = false;
                cached.Telemetry.IsPrinterOnline = false;
                cached.Telemetry.DeviceName = device.Name;
                cached.Telemetry.ConnectionMode = device.ConnectionMode;
                cached.Telemetry.SupportsDualExtruder = cached.Telemetry.SupportsDualExtruder ||
                                                        PrinterModelDetector.GetCapabilities(detectedModel).SupportsDualExtruder ||
                                                        cached.Telemetry.LeftNozzleTemp.HasValue;
                return cached.Telemetry;
            }
        }

        var emptySnapshot = PrinterStateSnapshot.CreateInitial(device.Serial, PrinterModelDetector.Detect(device.Serial, device.ModelName, device.ProductName));
        return MapSnapshotToDto(device, null, BambuSessionState.Disconnected, emptySnapshot);
    }

    public async Task DisconnectDeviceAsync(Guid? tenantId, Guid deviceId, CancellationToken cancellationToken = default)
    {
        var key = BuildSessionKey(tenantId, deviceId);
        if (_sessions.TryRemove(key, out var session))
        {
            session.State = BambuSessionState.Disconnected;
            await session.Printer.DisposeAsync();
        }
    }

    public async Task DisconnectAccountDevicesAsync(Guid? tenantId, Guid accountId, CancellationToken cancellationToken = default)
    {
        var matching = _sessions.Where(kvp => kvp.Value.TenantId == tenantId && kvp.Value.AccountId == accountId).Select(kvp => kvp.Key).ToList();
        foreach (var key in matching)
        {
            if (_sessions.TryRemove(key, out var session))
            {
                await session.Printer.DisposeAsync();
            }
        }
    }

    public async Task ReconcileSessionsAsync(CancellationToken cancellationToken = default)
    {
        // 1. Evict idle non-AutoConnect sessions
        var idleCutoff = _clock.Now.ToUniversalTime().AddMinutes(-Math.Max(1, _options.Value.IdleSessionTimeoutMinutes));
        foreach (var kvp in _sessions.ToArray())
        {
            var session = kvp.Value;
            if (!session.IsPersistentAutoConnect && session.LastAccessedAtUtc < idleCutoff)
            {
                if (_sessions.TryRemove(kvp.Key, out var removed))
                {
                    _logger.LogInformation("Closing idle Bambu printer session for {Serial} ({DeviceId}).", removed.Serial, removed.DeviceId);
                    await removed.Printer.DisposeAsync();
                }
            }
        }

        // 2. Ensure AutoConnect devices are connected
        using var scope = _scopeFactory.CreateScope();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var dataFilter = scope.ServiceProvider.GetRequiredService<Volo.Abp.Data.IDataFilter>();
        var deviceRepo = scope.ServiceProvider.GetRequiredService<IDeviceRepository>();

        List<Device> autoDevices;
        using (var uow = uowManager.Begin(requiresNew: true, isTransactional: false))
        {
            using (dataFilter.Disable<IMultiTenant>())
            {
                autoDevices = await deviceRepo.GetAutoConnectDevicesAsync(cancellationToken);
            }
            await uow.CompleteAsync(cancellationToken);
        }

        foreach (var device in autoDevices)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                await GetOrConnectAsync(device, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Background AutoConnect reconcile failed for printer {Serial}.", device.Serial);
            }
        }
    }

    public async Task DisconnectAllAsync(CancellationToken cancellationToken = default)
    {
        foreach (var key in _sessions.Keys.ToArray())
        {
            if (_sessions.TryRemove(key, out var session))
            {
                await session.Printer.DisposeAsync();
            }
        }
    }

    private async Task<BambuPrinterOptions> BuildPrinterOptionsAsync(
        IServiceProvider sp,
        IBambuCredentialProtector protector,
        Device device,
        CancellationToken cancellationToken)
    {
        var lanAccessCode = protector.Decrypt(device.EncryptedAccessCode);
        var detectedModel = PrinterModelDetector.Detect(device.Serial, device.ModelName, device.ProductName);

        if (device.ConnectionMode == PrinterConnectionMode.Lan)
        {
            if (string.IsNullOrWhiteSpace(device.IpAddress) || string.IsNullOrWhiteSpace(lanAccessCode))
            {
                throw new BusinessException(BambuLabPrinterErrorCodes.Devices.LanConfigurationRequired);
            }

            return BambuPrinterOptions.ForLan(device.IpAddress!, lanAccessCode!, device.Serial, detectedModel);
        }

        if (!device.AccountId.HasValue)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.CloudAccountRequired);
        }

        var accountRepo = sp.GetRequiredService<IBambuLabAccountRepository>();
        var cloudFactory = sp.GetRequiredService<IBambuCloudClientFactory>();
        var uowManager = sp.GetRequiredService<IUnitOfWorkManager>();

        using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
        var account = await accountRepo.GetAsync(device.AccountId.Value, cancellationToken: cancellationToken);
        var accessToken = protector.Decrypt(account.EncryptedAccessToken);

        if (!account.HasValidSession(_clock.Now.ToUniversalTime()) || string.IsNullOrWhiteSpace(accessToken))
        {
            using var cloud = cloudFactory.Create(account.CloudType);
            AccessTokenData? refreshed = null;

            if (account.LoginMethod == BambuAccountLoginMethod.Password)
            {
                var plainPassword = protector.Decrypt(account.EncryptedPassword);
                if (!string.IsNullOrWhiteSpace(plainPassword))
                {
                    var login = await cloud.LoginWithPasswordAsync(account.Account, plainPassword!, autoRequestEmailCodeWhenRequired: false, cancellationToken);
                    if (login.IsSuccess)
                    {
                        refreshed = login.TokenData;
                    }
                }
            }

            if (refreshed == null || string.IsNullOrWhiteSpace(refreshed.AccessToken))
            {
                throw new BusinessException(BambuLabPrinterErrorCodes.Accounts.SessionExpired);
            }

            accessToken = refreshed.AccessToken;
            account.UpdateCloudSession(
                account.LoginMethod,
                protector.Encrypt(refreshed.AccessToken)!,
                protector.Encrypt(refreshed.RefreshToken),
                refreshed.GetExpireOn().UtcDateTime,
                string.IsNullOrWhiteSpace(refreshed.GetUserName()) ? account.UserName : refreshed.GetUserName());

            await accountRepo.UpdateAsync(account, autoSave: true, cancellationToken: cancellationToken);
        }

        await uow.CompleteAsync(cancellationToken);

        var region = account.CloudType == BambuLabCloudTypeEnum.China ? BambuCloudRegion.China : BambuCloudRegion.Global;
        var lanIp = device.ConnectionMode == PrinterConnectionMode.Hybrid ? device.IpAddress : null;
        var lanCode = device.ConnectionMode == PrinterConnectionMode.Hybrid ? lanAccessCode : null;

        return BambuPrinterOptions.ForCloud(region, account.UserName, accessToken!, device.Serial, lanIp, lanCode, detectedModel);
    }

    private async Task HandleStateChangedAsync(ManagedSession session, PrinterStateSnapshot snapshot)
    {
        await CacheSnapshotAsync(session, snapshot);
        await EvaluateAndPublishProgressAsync(session, snapshot);
    }

    private static string? BuildProgressJobKey(PrintJobState job)
    {
        var task = job.TaskId?.Trim();
        var subtask = job.SubtaskName?.Trim();
        var file = job.FileName?.Trim();
        if (string.IsNullOrEmpty(task) && string.IsNullOrEmpty(subtask) && string.IsNullOrEmpty(file))
        {
            return null;
        }

        return $"{task}|{subtask}|{file}";
    }

    private static void SeedProgressBaseline(ManagedSession session, PrinterStateSnapshot snapshot)
    {
        var job = snapshot.PrintJob;
        var gs = job.GcodeState;
        if (gs == GcodeStateEnum.UNKNOWN)
        {
            return;
        }

        lock (session.ProgressSync)
        {
            session.ProgressBaselineInitialized = true;
            session.LastObservedProgressGcodeState = gs;
            if (gs is GcodeStateEnum.RUNNING or GcodeStateEnum.PAUSE)
            {
                session.ActiveProgressJobKey = BuildProgressJobKey(job);
                session.LastProgressPercent = Math.Clamp(job.ProgressPercent ?? 0, 0, 100);
                session.CarryOverPercentOnReset = null;
            }
            else
            {
                session.ActiveProgressJobKey = null;
                session.LastProgressPercent = 0;
                session.CarryOverPercentOnReset = job.ProgressPercent is > 0
                    ? Math.Clamp(job.ProgressPercent.Value, 0, 100)
                    : null;
            }
        }
    }

    private async Task EvaluateAndPublishProgressAsync(ManagedSession session, PrinterStateSnapshot snapshot)
    {
        var job = snapshot.PrintJob;
        var gs = job.GcodeState;
        if (gs == GcodeStateEnum.UNKNOWN)
        {
            return;
        }

        int? publishPrev = null;
        int? publishCurr = null;

        lock (session.ProgressSync)
        {
            if (!session.ProgressBaselineInitialized)
            {
                SeedProgressBaseline(session, snapshot);
                return;
            }

            var prevGs = session.LastObservedProgressGcodeState;
            session.LastObservedProgressGcodeState = gs;

            if (gs is GcodeStateEnum.RUNNING or GcodeStateEnum.PAUSE)
            {
                var jobKey = BuildProgressJobKey(job);
                var jobKeyChanged = session.ActiveProgressJobKey != null &&
                                    jobKey != null &&
                                    !string.Equals(session.ActiveProgressJobKey, jobKey, StringComparison.Ordinal);

                if (jobKeyChanged)
                {
                    session.LastProgressPercent = 0;
                    session.CarryOverPercentOnReset = null;
                }

                if (!string.IsNullOrEmpty(jobKey))
                {
                    session.ActiveProgressJobKey = jobKey;
                }

                if (job.ProgressPercent.HasValue)
                {
                    var clamped = Math.Clamp(job.ProgressPercent.Value, 0, 100);
                    if (session.CarryOverPercentOnReset.HasValue)
                    {
                        if (clamped < session.CarryOverPercentOnReset.Value)
                        {
                            session.CarryOverPercentOnReset = null;
                        }
                        else if (clamped == session.CarryOverPercentOnReset.Value)
                        {
                            return;
                        }
                        else
                        {
                            session.CarryOverPercentOnReset = null;
                        }
                    }

                    if (clamped == 0)
                    {
                        session.LastProgressPercent = 0;
                    }
                    else if (clamped > session.LastProgressPercent)
                    {
                        publishPrev = session.LastProgressPercent;
                        publishCurr = clamped;
                        session.LastProgressPercent = clamped;
                    }
                }
            }
            else if (gs == GcodeStateEnum.FINISH)
            {
                if (prevGs is GcodeStateEnum.RUNNING or GcodeStateEnum.PAUSE && job.ProgressPercent.HasValue)
                {
                    var clamped = Math.Clamp(job.ProgressPercent.Value, 0, 100);
                    if (!session.CarryOverPercentOnReset.HasValue && clamped > session.LastProgressPercent)
                    {
                        publishPrev = session.LastProgressPercent;
                        publishCurr = clamped;
                    }
                }

                session.ActiveProgressJobKey = null;
                session.LastProgressPercent = 0;
                session.CarryOverPercentOnReset = job.ProgressPercent is > 0
                    ? Math.Clamp(job.ProgressPercent.Value, 0, 100)
                    : null;
            }
            else
            {
                session.ActiveProgressJobKey = null;
                session.LastProgressPercent = 0;
                if (job.ProgressPercent is <= 0)
                {
                    session.CarryOverPercentOnReset = null;
                }
                else if (job.ProgressPercent.HasValue && prevGs is GcodeStateEnum.RUNNING or GcodeStateEnum.PAUSE or GcodeStateEnum.FINISH)
                {
                    session.CarryOverPercentOnReset = Math.Clamp(job.ProgressPercent.Value, 0, 100);
                }
            }
        }

        if (publishPrev.HasValue && publishCurr.HasValue)
        {
            var fileName = !string.IsNullOrWhiteSpace(job.SubtaskName) ? job.SubtaskName : job.FileName;
            using (_currentTenant.Change(session.TenantId))
            {
                await _distributedEventBus.PublishAsync(new PrinterProgressReachedEto
                {
                    DeviceId = session.DeviceId,
                    TenantId = session.TenantId,
                    OwnerId = session.OwnerId,
                    Serial = session.Serial,
                    DeviceName = session.DeviceName,
                    CurrentGcodeState = gs.ToString(),
                    CurrentStage = job.CurrentStage.ToString(),
                    PreviousProgressPercent = publishPrev.Value,
                    ProgressPercent = publishCurr.Value,
                    FileName = fileName,
                    OccurredAtUtc = _clock.Now.ToUniversalTime()
                }, onUnitOfWorkComplete: false);
            }
        }
    }

    private async Task CacheSnapshotAsync(ManagedSession session, PrinterStateSnapshot snapshot)
    {
        using (_currentTenant.Change(session.TenantId))
        {
            var dto = MapSnapshotToDtoCore(
                session.DeviceId,
                session.Serial,
                session.DeviceName,
                session.ConnectionMode,
                session.Printer,
                session.Printer.IsMqttConnected ? BambuSessionState.Connected : session.State,
                snapshot);

            await _telemetryCache.SetAsync(
                session.DeviceId.ToString("N"),
                new PrinterTelemetryCacheItem { Telemetry = dto },
                new Microsoft.Extensions.Caching.Distributed.DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(12)
                });
        }
    }

    private async Task HandlePrinterOnlineStateChangedAsync(ManagedSession session, bool isOnline)
    {
        await CacheSnapshotAsync(session, session.Printer.CurrentState);

        if (!session.OnlineBaselineLocked)
        {
            session.LastKnownOnlineState = isOnline;
            return;
        }

        if (session.LastKnownOnlineState == isOnline)
        {
            return;
        }

        session.LastKnownOnlineState = isOnline;

        using (_currentTenant.Change(session.TenantId))
        {
            await _distributedEventBus.PublishAsync(new PrinterOnlineStateChangedEto
            {
                DeviceId = session.DeviceId,
                TenantId = session.TenantId,
                OwnerId = session.OwnerId,
                Serial = session.Serial,
                DeviceName = session.DeviceName,
                IsOnline = isOnline,
                OccurredAtUtc = _clock.Now.ToUniversalTime()
            }, onUnitOfWorkComplete: false);
        }
    }

    private async Task HandlePrintStatusChangedAsync(ManagedSession session, PrintStatusEnum stage, GcodeStateEnum gcodeState)
    {
        var previous = session.LastPublishedGcodeState;
        session.LastPublishedGcodeState = gcodeState;

        var snapshot = session.Printer.CurrentState;
        var fileName = snapshot.PrintJob.SubtaskName ?? snapshot.PrintJob.FileName;
        var nowUtc = _clock.Now.ToUniversalTime();

        using (_currentTenant.Change(session.TenantId))
        {
            await _distributedEventBus.PublishAsync(new PrinterStatusChangedEto
            {
                DeviceId = session.DeviceId,
                TenantId = session.TenantId,
                OwnerId = session.OwnerId,
                Serial = session.Serial,
                DeviceName = session.DeviceName,
                PreviousGcodeState = previous.ToString(),
                CurrentGcodeState = gcodeState.ToString(),
                CurrentStage = stage.ToString(),
                ProgressPercent = snapshot.PrintJob.ProgressPercent,
                FileName = fileName,
                OccurredAtUtc = nowUtc
            }, onUnitOfWorkComplete: false);

            if (previous is GcodeStateEnum.RUNNING or GcodeStateEnum.PAUSE or GcodeStateEnum.PREPARE &&
                gcodeState is GcodeStateEnum.FINISH or GcodeStateEnum.FAILED)
            {
                await _distributedEventBus.PublishAsync(new PrintJobFinishedEto
                {
                    DeviceId = session.DeviceId,
                    TenantId = session.TenantId,
                    OwnerId = session.OwnerId,
                    Serial = session.Serial,
                    DeviceName = session.DeviceName,
                    IsSucceeded = gcodeState == GcodeStateEnum.FINISH,
                    FinalGcodeState = gcodeState.ToString(),
                    FileName = fileName,
                    OccurredAtUtc = nowUtc
                }, onUnitOfWorkComplete: false);
            }
        }
    }

    private async Task HandleHmsErrorsChangedAsync(ManagedSession session, IReadOnlyList<HmsErrorEntry> errors)
    {
        if (errors.Count == 0)
        {
            lock (session.ActiveFaultCodes)
            {
                session.ActiveFaultCodes.Clear();
            }
            return;
        }

        List<string> newlyDetected;
        lock (session.ActiveFaultCodes)
        {
            var incoming = errors
                .Select(e => e.FormattedCode)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            newlyDetected = incoming
                .Where(c => !session.ActiveFaultCodes.Contains(c))
                .ToList();

            session.ActiveFaultCodes.Clear();
            foreach (var code in incoming)
            {
                session.ActiveFaultCodes.Add(code);
            }
        }

        if (!session.OnlineBaselineLocked || newlyDetected.Count == 0)
        {
            return;
        }

        using (_currentTenant.Change(session.TenantId))
        {
            await _distributedEventBus.PublishAsync(new PrinterHmsFaultEto
            {
                DeviceId = session.DeviceId,
                TenantId = session.TenantId,
                OwnerId = session.OwnerId,
                Serial = session.Serial,
                DeviceName = session.DeviceName,
                FaultCodes = newlyDetected,
                OccurredAtUtc = _clock.Now.ToUniversalTime()
            }, onUnitOfWorkComplete: false);
        }
    }

    private static PrinterTelemetryDto MapSnapshotToDto(
        Device device,
        IPrinter? printer,
        BambuSessionState sessionState,
        PrinterStateSnapshot snapshot)
    {
        return MapSnapshotToDtoCore(
            device.Id,
            device.Serial,
            device.Name,
            device.ConnectionMode,
            printer,
            sessionState,
            snapshot);
    }

    private static PrinterTelemetryDto MapSnapshotToDtoCore(
        Guid deviceId,
        string serial,
        string deviceName,
        PrinterConnectionMode mode,
        IPrinter? printer,
        BambuSessionState sessionState,
        PrinterStateSnapshot snapshot)
    {
        var camDesc = printer?.GetCameraDescriptor();
        var isMqttConnected = printer?.IsMqttConnected ?? false;
        var isPrinterOnline = isMqttConnected && (printer?.IsPrinterOnline ?? snapshot.Info.IsOnline);
        var supportsDualExtruder = snapshot.Info.Capabilities.SupportsDualExtruder || snapshot.Temperatures.SecondaryNozzleTemp.HasValue;
        return new PrinterTelemetryDto
        {
            DeviceId = deviceId,
            Serial = serial,
            DeviceName = deviceName,
            DetectedModel = snapshot.Info.Model.ToString(),
            ConnectionMode = mode,
            SessionState = sessionState,
            IsMqttConnected = isMqttConnected,
            IsPrinterOnline = isPrinterOnline,
            CanUseLocalFtps = printer?.CanUseLocalFtps ?? (mode is PrinterConnectionMode.Lan or PrinterConnectionMode.Hybrid),
            CanUseLocalCamera = printer?.CanUseLocalCamera ?? (mode is PrinterConnectionMode.Lan or PrinterConnectionMode.Hybrid),
            SupportsDualExtruder = supportsDualExtruder,
            ActiveExtruderIndex = snapshot.Temperatures.ActiveExtruderIndex,
            FirmwareVersion = snapshot.Info.FirmwareVersion,
            WifiSignalDbm = snapshot.Info.WifiSignalDbm,
            UpdatedAtUtc = snapshot.Info.UpdatedAtUtc.UtcDateTime,
            LastReportAtUtc = snapshot.Info.LastReportAtUtc?.UtcDateTime,
            NozzleTemp = snapshot.Temperatures.NozzleTemp,
            NozzleTargetTemp = snapshot.Temperatures.NozzleTargetTemp,
            LeftNozzleTemp = snapshot.Temperatures.SecondaryNozzleTemp,
            LeftNozzleTargetTemp = snapshot.Temperatures.SecondaryNozzleTargetTemp,
            BedTemp = snapshot.Temperatures.BedTemp,
            BedTargetTemp = snapshot.Temperatures.BedTargetTemp,
            ChamberTemp = snapshot.Temperatures.ChamberTemp,
            ChamberTargetTemp = snapshot.Temperatures.ChamberTargetTemp,
            PartCoolingFanPercent = snapshot.Fans.PartCoolingPercent,
            AuxiliaryFanPercent = snapshot.Fans.AuxiliaryPercent,
            ChamberFanPercent = snapshot.Fans.ChamberPercent,
            HeatbreakFanPercent = snapshot.Fans.HeatbreakPercent,
            GcodeState = snapshot.PrintJob.GcodeState.ToString(),
            CurrentStage = snapshot.PrintJob.CurrentStage.ToString(),
            ProgressPercent = snapshot.PrintJob.ProgressPercent,
            RemainingMinutes = snapshot.PrintJob.RemainingMinutes,
            CurrentLayer = snapshot.PrintJob.CurrentLayer,
            TotalLayers = snapshot.PrintJob.TotalLayers,
            FileName = snapshot.PrintJob.FileName,
            SubtaskName = snapshot.PrintJob.SubtaskName,
            SpeedLevel = (int)snapshot.PrintJob.SpeedLevel,
            SpeedMagnitudePercent = snapshot.PrintJob.SpeedMagnitudePercent,
            NozzleDiameter = snapshot.PrintJob.NozzleDiameter,
            NozzleType = snapshot.PrintJob.NozzleType.ToString(),
            LeftNozzleDiameter = snapshot.PrintJob.SecondaryNozzleDiameter,
            LeftNozzleType = snapshot.PrintJob.SecondaryNozzleType?.ToString(),
            SkippedObjectIds = snapshot.PrintJob.SkippedObjectIds.ToList(),
            ChamberLight = snapshot.LightsAndCamera.ChamberLight.ToString(),
            IsDoorOpen = snapshot.Health.IsDoorOpen,
            HasSdCard = snapshot.Health.HasSdCard,
            MqttSignatureRequired = snapshot.Health.MqttSignatureRequired,
            WriteControlRejected = snapshot.Health.WriteControlRejected,
            LastCommandErrorReason = snapshot.Health.LastCommandErrorReason,
            ActiveTrayId = snapshot.Ams.ActiveTrayId,
            AmsUnits = snapshot.Ams.Units.Select(u => new PrinterAmsUnitDto
            {
                Id = u.Id,
                HumidityLevel = u.Humidity,
                HumidityRawPercent = u.HumidityRawPercent,
                Temperature = u.Temperature,
                RemainingDryingMinutes = u.RemainingDryingMinutes,
                Trays = u.FilamentTrays.Values.OrderBy(t => t.Id).Select(MapTray).ToList()
            }).ToList(),
            ExternalSpool = snapshot.Ams.ExternalSpool == null ? null : MapTray(snapshot.Ams.ExternalSpool),
            HmsAlerts = snapshot.Health.HmsErrors.Select(h => new PrinterHmsAlertDto
            {
                Code = h.FormattedCode,
                Module = h.Module,
                Severity = h.Severity
            }).ToList(),
            Camera = new PrinterCameraInfoDto
            {
                StreamType = (camDesc?.StreamType ?? snapshot.Info.Capabilities.CameraType).ToString(),
                IsAvailable = camDesc?.IsAvailable ?? false,
                RtspsUrl = camDesc?.RtspsUrl,
                Port = camDesc?.Port
            }
        };
    }

    private static PrinterFilamentTrayDto MapTray(FilamentTray tray) => new()
    {
        Id = tray.Id,
        TrayInfoIdx = tray.TrayInfoIdx,
        TrayType = tray.TrayType,
        DisplayName = tray.FilamentDisplayName,
        ColorHex = tray.TrayColor,
        NozzleTempMin = tray.NozzleTempMin,
        NozzleTempMax = tray.NozzleTempMax,
        RemainPercent = tray.RemainPercent,
        IsEmpty = tray.IsEmpty
    };
}
