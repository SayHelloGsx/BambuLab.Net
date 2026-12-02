using System;
using System.Buffers;
using System.Collections.Generic;
using System.Security.Authentication;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Exceptions;
using BambuLab.Sdk.Json;
using BambuLab.Sdk.Logging;
using BambuLab.Sdk.Models;
using MQTTnet;

namespace BambuLab.Sdk.Mqtt;

public class BambuLabMqttClient : IAsyncDisposable
{
    private static readonly TimeSpan ThrottledPushAllCooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan WatchdogTickInterval = TimeSpan.FromSeconds(5);

    private readonly IBambuSdkLogger _logger;
    private readonly BambuStateReducer _reducer;
    private CancellationTokenSource? _reconnectCts;
    private CancellationTokenSource? _watchdogCts;
    private volatile TaskCompletionSource<bool>? _firstReportTcs;
    private volatile bool _intentionalDisconnect;
    private long _lastMessageTicksUtc;
    private DateTimeOffset _lastPushAllUtc = DateTimeOffset.MinValue;

    protected virtual string Hostname { get; }
    protected virtual string Access { get; }
    protected virtual string Username { get; }
    protected virtual string PrinterSerial { get; }
    protected virtual int Port { get; }
    protected virtual int TimeoutSeconds { get; }
    protected virtual int WatchdogOfflineTimeoutSeconds { get; }
    protected virtual bool AutoReconnect { get; }
    protected virtual IMqttClient Client { get; }
    protected virtual MqttClientOptions Options { get; }
    protected virtual string CommandTopic { get; }
    protected virtual string ReportTopic { get; }
    protected virtual IJsonSerializer JsonSerializer => DefaultSerializer;

    private static readonly IJsonSerializer DefaultSerializer = new DefaultJsonSerializer();

    public event Func<PrinterStateSnapshot, Task>? OnStateSnapshotUpdatedAsync;
    public event Func<bool, Task>? OnConnectionStateChangedAsync;
    public event Func<bool, Task>? OnPrinterOnlineStateChangedAsync;
    public event Func<Task>? OnDisconnectedAsync;

    public virtual bool IsConnected => Client.IsConnected;

    public virtual bool IsPrinterOnline => IsConnected && _reducer.Snapshot.Info.IsOnline;

    public DateTimeOffset? LastMessageReceivedUtc
    {
        get
        {
            var ticks = Interlocked.Read(ref _lastMessageTicksUtc);
            return ticks > 0 ? new DateTimeOffset(ticks, TimeSpan.Zero) : null;
        }
    }

    public PrinterStateSnapshot CurrentSnapshot => _reducer.Snapshot;

    public BambuLabMqttClient(
        string hostname,
        string access,
        string printerSerial,
        string username,
        int port = 8883,
        int timeout = 60,
        bool autoReconnect = true,
        PrinterModel? knownModel = null,
        IBambuSdkLogger? logger = null,
        int watchdogOfflineTimeoutSeconds = 60)
    {
        Hostname = hostname;
        Access = access;
        Username = username;
        PrinterSerial = printerSerial;
        Port = port;
        TimeoutSeconds = timeout;
        WatchdogOfflineTimeoutSeconds = Math.Max(10, watchdogOfflineTimeoutSeconds);
        AutoReconnect = autoReconnect;
        _logger = logger ?? NullBambuSdkLogger.Instance;
        _reducer = new BambuStateReducer(printerSerial, knownModel);

        CommandTopic = $"device/{printerSerial}/request";
        ReportTopic = $"device/{printerSerial}/report";

        var factory = new MqttClientFactory();
        Client = factory.CreateMqttClient();

        // Align with ha-bambulab: MQTT v3.1.1 + clean_session=True, and cap local LAN connections to TLS 1.2
        // because P2S/local firmwares can stall on TLS 1.3 ClientHello.
        var isLocalLan = string.Equals(username, "bblp", StringComparison.OrdinalIgnoreCase);
        Options = new MqttClientOptionsBuilder()
            .WithClientId($"ha-bambulab-net-{Guid.NewGuid():N}")
            .WithProtocolVersion(MQTTnet.Formatter.MqttProtocolVersion.V311)
            .WithCleanSession()
            .WithCredentials(username, access)
            .WithTcpServer(hostname, port)
            .WithTimeout(TimeSpan.FromSeconds(Math.Max(5, timeout)))
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(30))
            .WithTlsOptions(new MqttClientTlsOptions
            {
                UseTls = true,
                SslProtocol = isLocalLan ? SslProtocols.Tls12 : (SslProtocols.Tls12 | SslProtocols.Tls13),
                CertificateValidationHandler = _ => true
            })
            .Build();

        Client.ConnectedAsync += HandleConnectedAsync;
        Client.ApplicationMessageReceivedAsync += HandleMessageReceivedAsync;
        Client.DisconnectedAsync += HandleDisconnectedAsync;
    }

    public virtual async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        _intentionalDisconnect = false;
        _reconnectCts?.Cancel();
        _reconnectCts?.Dispose();
        _reconnectCts = new CancellationTokenSource();

        if (!Client.IsConnected)
        {
            await Client.ConnectAsync(Options, cancellationToken);
        }
    }

    public virtual async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        _intentionalDisconnect = true;
        _reconnectCts?.Cancel();
        StopWatchdog();

        if (Client.IsConnected)
        {
            await Client.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().WithReason(MqttClientDisconnectOptionsReason.NormalDisconnection).Build(), cancellationToken);
        }
    }

    public virtual async Task<bool> WaitForFirstReportAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (IsPrinterOnline)
        {
            return true;
        }

        var tcs = _firstReportTcs;
        if (tcs == null || !IsConnected || timeout <= TimeSpan.Zero)
        {
            return IsPrinterOnline;
        }

        var completed = await Task.WhenAny(tcs.Task, Task.Delay(timeout, cancellationToken));
        if (completed != tcs.Task && cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        return IsPrinterOnline;
    }

    /// <summary>
    /// Requests a full state push ('pushall' + 'get_version') with built-in cooldown protection for P1/A1 controllers.
    /// </summary>
    public virtual async Task<bool> RequestFullRefreshAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        if (!IsConnected)
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        var throttleRequired = _reducer.Snapshot.Info.Capabilities.RequiresPushAllThrottle;
        if (!force && throttleRequired && now - _lastPushAllUtc < ThrottledPushAllCooldown)
        {
            return true;
        }

        _lastPushAllUtc = now;

        var versionSent = await PublishRawAsync(Commands.BuildGetVersion(0), cancellationToken);
        var pushAllSent = await PublishRawAsync(Commands.BuildPushAll(0), cancellationToken);
        return versionSent && pushAllSent;
    }

    public virtual async Task<bool> SendGcodeLineAsync(string gcodeCommand, CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, object>
        {
            ["print"] = new Dictionary<string, object>
            {
                ["sequence_id"] = "0",
                ["command"] = "gcode_line",
                ["param"] = gcodeCommand
            }
        };

        return await PublishCommandAsync(payload, cancellationToken);
    }

    public virtual async Task<bool> PublishCommandAsync(string payload, CancellationToken cancellationToken = default)
    {
        return await PublishRawAsync(payload, cancellationToken);
    }

    public virtual async Task<bool> PublishCommandAsync(Dictionary<string, object> payload, CancellationToken cancellationToken = default)
    {
        var json = await JsonSerializer.SerializeAsync(payload, camelCase: false);
        return await PublishRawAsync(json, cancellationToken);
    }

    protected virtual async Task<bool> PublishRawAsync(string jsonPayload, CancellationToken cancellationToken)
    {
        if (!IsConnected)
        {
            throw new BambuLabMQTTException(ErrorCodes.MQTTClient.ClientIsNotConnected, "MQTT client is not connected to the printer.");
        }

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(CommandTopic)
            .WithPayload(jsonPayload)
            .Build();

        var result = await Client.PublishAsync(message, cancellationToken);
        return result.IsSuccess;
    }

    protected virtual async Task HandleConnectedAsync(MqttClientConnectedEventArgs e)
    {
        _logger.Info($"Connected to Bambu MQTT broker {Hostname}:{Port} for printer {PrinterSerial} (awaiting printer report).");
        _reducer.SetOnline(false);
        _firstReportTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        await Client.SubscribeAsync(new MqttTopicFilterBuilder().WithTopic(ReportTopic).Build());
        await RequestFullRefreshAsync(force: true);
        StartWatchdog();

        if (OnConnectionStateChangedAsync != null)
        {
            await OnConnectionStateChangedAsync.Invoke(true);
        }
    }

    protected virtual async Task HandleDisconnectedAsync(MqttClientDisconnectedEventArgs args)
    {
        StopWatchdog();
        var wasOnline = _reducer.Snapshot.Info.IsOnline;
        var offlineSnapshot = _reducer.SetOnline(false);
        _firstReportTcs?.TrySetResult(false);

        if (wasOnline)
        {
            if (OnPrinterOnlineStateChangedAsync != null)
            {
                await OnPrinterOnlineStateChangedAsync.Invoke(false);
            }

            if (OnStateSnapshotUpdatedAsync != null)
            {
                await OnStateSnapshotUpdatedAsync.Invoke(offlineSnapshot);
            }
        }

        if (OnDisconnectedAsync != null)
        {
            await OnDisconnectedAsync.Invoke();
        }

        if (OnConnectionStateChangedAsync != null)
        {
            await OnConnectionStateChangedAsync.Invoke(false);
        }

        if (!_intentionalDisconnect && AutoReconnect)
        {
            var token = _reconnectCts?.Token ?? CancellationToken.None;
            _ = Task.Run(() => ReconnectLoopAsync(token), token);
        }
    }

    private void StartWatchdog()
    {
        StopWatchdog();
        var cts = new CancellationTokenSource();
        _watchdogCts = cts;
        _ = Task.Run(() => WatchdogLoopAsync(cts.Token), cts.Token);
    }

    private void StopWatchdog()
    {
        var cts = Interlocked.Exchange(ref _watchdogCts, null);
        if (cts != null)
        {
            cts.Cancel();
            cts.Dispose();
        }
    }

    private async Task WatchdogLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && !_intentionalDisconnect && IsConnected)
        {
            try
            {
                await Task.Delay(WatchdogTickInterval, cancellationToken);
                await EvaluateWatchdogAsync(DateTimeOffset.UtcNow, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.Warning($"Watchdog check failed for printer {PrinterSerial}.", ex);
            }
        }
    }

    /// <summary>
    /// Evaluates printer heartbeat freshness strictly matching ha-bambulab's WatchdogThread (60s silence -> offline + START_PUSH).
    /// </summary>
    public virtual async Task EvaluateWatchdogAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken = default)
    {
        if (!IsConnected || !_reducer.Snapshot.Info.IsOnline)
        {
            return;
        }

        var lastTicks = Interlocked.Read(ref _lastMessageTicksUtc);
        if (lastTicks <= 0)
        {
            return;
        }

        var silence = nowUtc - new DateTimeOffset(lastTicks, TimeSpan.Zero);
        if (silence >= TimeSpan.FromSeconds(WatchdogOfflineTimeoutSeconds))
        {
            var offlineSnapshot = _reducer.SetOnline(false);
            _logger.Info($"Watchdog fired: printer {PrinterSerial} marked OFFLINE after {silence.TotalSeconds:F0}s without telemetry.");

            if (OnPrinterOnlineStateChangedAsync != null)
            {
                await OnPrinterOnlineStateChangedAsync.Invoke(false);
            }

            if (OnStateSnapshotUpdatedAsync != null)
            {
                await OnStateSnapshotUpdatedAsync.Invoke(offlineSnapshot);
            }

            try
            {
                await PublishRawAsync(Commands.BuildStartPush(0), cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.Warning($"Failed to publish START_PUSH on watchdog timeout for printer {PrinterSerial}.", ex);
            }
        }
    }

    private async Task ReconnectLoopAsync(CancellationToken cancellationToken)
    {
        var attempt = 0;
        while (!cancellationToken.IsCancellationRequested && !_intentionalDisconnect && !Client.IsConnected)
        {
            attempt++;
            var delaySeconds = Math.Min(30, (int)Math.Pow(2, Math.Min(attempt, 5)));
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), cancellationToken);
                if (!Client.IsConnected && !_intentionalDisconnect)
                {
                    await Client.ConnectAsync(Options, cancellationToken);
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.Warning($"MQTT reconnect attempt #{attempt} for {PrinterSerial} failed.", ex);
            }
        }
    }

    protected virtual async Task HandleMessageReceivedAsync(MqttApplicationMessageReceivedEventArgs e)
    {
        var payload = e.ApplicationMessage.Payload;
        if (payload.IsEmpty)
        {
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(payload);
            await ProcessReportPayloadAsync(doc.RootElement, DateTimeOffset.UtcNow);
        }
        catch (Exception ex)
        {
            _logger.Warning($"Failed to parse MQTT report payload for printer {PrinterSerial}.", ex);
        }
    }

    protected virtual async Task ProcessReportPayloadAsync(JsonElement rootElement, DateTimeOffset receivedAtUtc)
    {
        // Handle Bambu Cloud MQTT feed client connect/disconnect events (per ha-bambulab bambu_client.py on_message)
        if (rootElement.TryGetProperty("event", out var evtObj) && evtObj.ValueKind == JsonValueKind.Object)
        {
            var evtType = evtObj.TryGetProperty("event", out var innerEvt) && innerEvt.ValueKind == JsonValueKind.String
                ? innerEvt.GetString()
                : null;

            if (string.Equals(evtType, "client.disconnected", StringComparison.OrdinalIgnoreCase))
            {
                var prevOnline = _reducer.Snapshot.Info.IsOnline;
                var offlineSnap = _reducer.SetOnline(false);
                if (prevOnline && OnPrinterOnlineStateChangedAsync != null)
                {
                    await OnPrinterOnlineStateChangedAsync.Invoke(false);
                }
                if (OnStateSnapshotUpdatedAsync != null)
                {
                    await OnStateSnapshotUpdatedAsync.Invoke(offlineSnap);
                }
                return;
            }

            if (string.Equals(evtType, "client.connected", StringComparison.OrdinalIgnoreCase))
            {
                await RequestFullRefreshAsync(force: true);
                return;
            }

            return;
        }

        Interlocked.Exchange(ref _lastMessageTicksUtc, receivedAtUtc.UtcTicks);

        var wasOnline = _reducer.Snapshot.Info.IsOnline;
        var snapshot = _reducer.ApplyMessage(rootElement, out var changedKeys);
        _firstReportTcs?.TrySetResult(true);

        if (!wasOnline)
        {
            _logger.Info($"Printer {PrinterSerial} is now ONLINE.");
            if (OnPrinterOnlineStateChangedAsync != null)
            {
                await OnPrinterOnlineStateChangedAsync.Invoke(true);
            }

            // If the printer powered on well after initial broker connect, request a full state dump once.
            if (receivedAtUtc - _lastPushAllUtc >= TimeSpan.FromSeconds(10))
            {
                try
                {
                    await RequestFullRefreshAsync(force: false);
                }
                catch (Exception ex)
                {
                    _logger.Warning($"Failed to request full refresh upon printer {PrinterSerial} online transition.", ex);
                }
            }
        }

        if (OnStateSnapshotUpdatedAsync != null)
        {
            await OnStateSnapshotUpdatedAsync.Invoke(snapshot);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        StopWatchdog();
        _reconnectCts?.Dispose();
        Client.Dispose();
    }
}
