using System;
using System.IO;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Localization;

namespace Gsx.Setup.Hosting;

public sealed class SetupIpcEndpointOptions
{
    public string? ExplicitTransport { get; set; }

    public string? ExplicitAddress { get; set; }

    public string? ExplicitAuthToken { get; set; }

    public bool WriteEndpointManifest { get; set; } = true;

    public bool ExitAfterClientDisconnect { get; set; }

    public TimeSpan? IdleShutdownTimeout { get; set; }
}

public class SetupIpcRequestDispatcher
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ISetupHostReloadCoordinator _reloadCoordinator;
    private readonly ILogger<SetupIpcRequestDispatcher> _logger;

    public SetupIpcRequestDispatcher(
        IServiceScopeFactory scopeFactory,
        ISetupHostReloadCoordinator reloadCoordinator,
        ILogger<SetupIpcRequestDispatcher> logger)
    {
        _scopeFactory = scopeFactory;
        _reloadCoordinator = reloadCoordinator;
        _logger = logger;
    }

    public async Task<SetupIpcResponse> DispatchAsync(
        SetupIpcRequest request,
        string expectedAuthToken,
        CancellationToken cancellationToken = default)
    {
        if (!FixedTimeEqualsString(request.AuthToken, expectedAuthToken))
        {
            return SetupIpcResponse.Fail(
                request.RequestId,
                "Setup:UnauthorizedIpc",
                "Local IPC authentication token verification failed. Ensure you have permission to read the host's App_Data token file.");
        }

        using var cultureScope = !string.IsNullOrWhiteSpace(request.Culture)
            ? CultureHelper.Use(request.Culture!)
            : null;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var setupManager = scope.ServiceProvider.GetRequiredService<SetupManager>();

        try
        {
            switch (request.Command)
            {
                case SetupIpcCommandNames.Ping:
                case SetupIpcCommandNames.GetStatus:
                {
                    var status = await setupManager.GetStatusAsync(cancellationToken);
                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = true,
                        Status = status
                    };
                }

                case SetupIpcCommandNames.GetSchema:
                {
                    var schema = await setupManager.GetSchemaAsync(SetupExecutionChannel.LocalCli, cancellationToken);
                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = true,
                        Schema = schema,
                        Status = schema.Status
                    };
                }

                case SetupIpcCommandNames.ValidateStep:
                {
                    if (string.IsNullOrWhiteSpace(request.StepId))
                    {
                        return SetupIpcResponse.Fail(request.RequestId, SetupErrorCodes.StepNotFound, "StepId is required.");
                    }

                    var validation = await setupManager.ValidateStepAsync(
                        SetupExecutionChannel.LocalCli,
                        request.StepId!,
                        request.Values,
                        cancellationToken);

                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = validation.Succeeded,
                        ErrorMessage = validation.Succeeded ? null : validation.SummaryMessage,
                        ValidationResult = validation
                    };
                }

                case SetupIpcCommandNames.ApplyStep:
                {
                    if (string.IsNullOrWhiteSpace(request.StepId))
                    {
                        return SetupIpcResponse.Fail(request.RequestId, SetupErrorCodes.StepNotFound, "StepId is required.");
                    }

                    var stamp = request.ConcurrencyStamp;
                    if (string.IsNullOrWhiteSpace(stamp))
                    {
                        var current = await setupManager.GetStatusAsync(cancellationToken);
                        stamp = current.ConcurrencyStamp;
                    }

                    var execResult = await setupManager.ApplyStepAsync(
                        SetupExecutionChannel.LocalCli,
                        request.StepId!,
                        stamp!,
                        request.Values,
                        request.CompleteAfterApply,
                        cancellationToken);

                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = execResult.Succeeded,
                        ErrorMessage = execResult.Succeeded ? null : execResult.Message,
                        ExecutionResult = execResult
                    };
                }

                case SetupIpcCommandNames.CompleteSetup:
                {
                    var stamp = request.ConcurrencyStamp;
                    if (string.IsNullOrWhiteSpace(stamp))
                    {
                        var current = await setupManager.GetStatusAsync(cancellationToken);
                        stamp = current.ConcurrencyStamp;
                    }

                    var status = await setupManager.CompleteSetupAsync(
                        SetupExecutionChannel.LocalCli,
                        stamp!,
                        cancellationToken);

                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = true,
                        Status = status
                    };
                }

                case SetupIpcCommandNames.ReloadHost:
                {
                    _reloadCoordinator.RequestReload("Manual reload requested via LocalCli.");
                    var status = await setupManager.GetStatusAsync(cancellationToken);
                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = true,
                        Status = status
                    };
                }

                default:
                    return SetupIpcResponse.Fail(
                        request.RequestId,
                        "Setup:UnknownCommand",
                        $"Unsupported IPC command '{request.Command}'.");
            }
        }
        catch (BusinessException bex)
        {
            return SetupIpcResponse.Fail(
                request.RequestId,
                bex.Code ?? SetupErrorCodes.ExecutionFailed,
                bex.Message);
        }
        catch (AbpDbConcurrencyException cex)
        {
            return SetupIpcResponse.Fail(
                request.RequestId,
                "Setup:ConcurrencyConflict",
                cex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception while executing setup IPC command {Command}.", request.Command);
            return SetupIpcResponse.Fail(
                request.RequestId,
                SetupErrorCodes.ExecutionFailed,
                ex.Message);
        }
    }

    private static bool FixedTimeEqualsString(string? left, string? right)
    {
        if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
        {
            return false;
        }

        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}

public sealed class SetupIpcServer : IAsyncDisposable
{
    private readonly ISetupDataDirectoryResolver _directoryResolver;
    private readonly SetupIpcRequestDispatcher _dispatcher;
    private readonly SetupOptions _setupOptions;
    private readonly SetupIpcEndpointOptions _endpointOptions;
    private readonly ILogger<SetupIpcServer> _logger;

    private CancellationTokenSource? _cts;
    private Task? _acceptLoopTask;
    private Socket? _unixListenerSocket;
    private string? _unixSocketPathToClean;
    private long _lastActivityTicks;

    public SetupIpcServer(
        ISetupDataDirectoryResolver directoryResolver,
        SetupIpcRequestDispatcher dispatcher,
        IOptions<SetupOptions> setupOptions,
        SetupIpcEndpointOptions endpointOptions,
        ILogger<SetupIpcServer> logger)
    {
        _directoryResolver = directoryResolver;
        _dispatcher = dispatcher;
        _setupOptions = setupOptions.Value;
        _endpointOptions = endpointOptions;
        _logger = logger;
        _lastActivityTicks = Environment.TickCount64;
    }

    public string Transport { get; private set; } = string.Empty;

    public string Address { get; private set; } = string.Empty;

    public string AuthToken { get; private set; } = string.Empty;

    public Task? CompletionTask => _acceptLoopTask;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var dataDir = _directoryResolver.EnsureDataDirectoryExists();
        var contentRoot = _directoryResolver.GetContentRootDirectory();

        Transport = !string.IsNullOrWhiteSpace(_endpointOptions.ExplicitTransport)
            ? _endpointOptions.ExplicitTransport!
            : (OperatingSystem.IsWindows()
                ? SetupIpcTransportNames.NamedPipe
                : SetupIpcTransportNames.UnixDomainSocket);

        var tokenFilePath = Path.Combine(dataDir, SetupConsts.IpcTokenFileName);
        if (!string.IsNullOrWhiteSpace(_endpointOptions.ExplicitAuthToken))
        {
            AuthToken = _endpointOptions.ExplicitAuthToken!;
        }
        else
        {
            AuthToken = await LoadOrCreateTokenFileAsync(tokenFilePath, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(_endpointOptions.ExplicitAddress))
        {
            Address = _endpointOptions.ExplicitAddress!;
        }
        else if (Transport == SetupIpcTransportNames.NamedPipe)
        {
            Address = ComputeDeterministicPipeName(dataDir);
        }
        else
        {
            Address = ResolveUnixSocketPath(dataDir);
        }

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        if (_endpointOptions.IdleShutdownTimeout.HasValue)
        {
            _ = MonitorIdleTimeoutAsync(_endpointOptions.IdleShutdownTimeout.Value, _cts);
        }

        if (Transport == SetupIpcTransportNames.UnixDomainSocket)
        {
            StartUnixDomainSocketListener(Address);
            _acceptLoopTask = RunUnixAcceptLoopAsync(_cts.Token);
        }
        else
        {
            _acceptLoopTask = RunNamedPipeAcceptLoopAsync(Address, _cts.Token);
        }

        if (_endpointOptions.WriteEndpointManifest)
        {
            var manifest = new SetupEndpointManifest
            {
                Transport = Transport,
                Address = Address,
                TokenFilePath = tokenFilePath,
                HostAssemblyPath = ResolveEntryHostAssemblyPath(),
                ContentRootPath = contentRoot,
                DataDirectory = dataDir,
                ApplicationName = _setupOptions.ApplicationName,
                ProcessId = Environment.ProcessId,
                UpdatedAtUtc = DateTime.UtcNow
            };

            var manifestPath = Path.Combine(dataDir, SetupConsts.EndpointManifestFileName);
            var json = JsonSerializer.SerializeToUtf8Bytes(manifest, SetupJsonSerializer.IndentedOptions);
            await File.WriteAllBytesAsync(manifestPath, json, cancellationToken);
            TryRestrictFilePermissions(manifestPath);
        }

        _logger.LogInformation("Setup Local IPC server listening on {Transport} ({Address}).", Transport, Address);
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (_cts != null)
        {
            await _cts.CancelAsync();
        }

        try
        {
            _unixListenerSocket?.Dispose();
        }
        catch
        {
            // Ignore listener disposal errors during shutdown.
        }

        if (_acceptLoopTask != null)
        {
            try
            {
                await _acceptLoopTask.WaitAsync(TimeSpan.FromSeconds(3), cancellationToken);
            }
            catch
            {
                // Ignore cancellation/timeout during stop.
            }
        }

        CleanupUnixSocketFile();
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _cts?.Dispose();
    }

    private void StartUnixDomainSocketListener(string socketPath)
    {
        var parentDir = Path.GetDirectoryName(socketPath);
        if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
        {
            Directory.CreateDirectory(parentDir);
            if (!OperatingSystem.IsWindows())
            {
                try
                {
                    File.SetUnixFileMode(
                        parentDir,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                }
                catch
                {
                    // Ignore chmod unsupported filesystems.
                }
            }
        }

        if (File.Exists(socketPath))
        {
            File.Delete(socketPath);
        }

        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        socket.Bind(new UnixDomainSocketEndPoint(socketPath));
        TryRestrictFilePermissions(socketPath);
        socket.Listen(8);

        _unixListenerSocket = socket;
        _unixSocketPathToClean = socketPath;
    }

    private async Task RunUnixAcceptLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && _unixListenerSocket != null)
        {
            if (HasIdleTimedOut())
            {
                break;
            }

            Socket client;
            try
            {
                client = await _unixListenerSocket.AcceptAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error accepting Unix domain socket IPC connection.");
                await Task.Delay(100, cancellationToken);
                continue;
            }

            Interlocked.Exchange(ref _lastActivityTicks, Environment.TickCount64);
            _ = HandleClientStreamAsync(new NetworkStream(client, ownsSocket: true), cancellationToken);
        }
    }

    private async Task RunNamedPipeAcceptLoopAsync(string pipeName, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            if (HasIdleTimedOut())
            {
                break;
            }

            NamedPipeServerStream pipeServer = CreateSecuredNamedPipeServer(pipeName);
            try
            {
                await pipeServer.WaitForConnectionAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                await pipeServer.DisposeAsync();
                break;
            }
            catch (Exception ex)
            {
                await pipeServer.DisposeAsync();
                _logger.LogWarning(ex, "Error waiting for Named Pipe IPC connection.");
                await Task.Delay(100, cancellationToken);
                continue;
            }

            Interlocked.Exchange(ref _lastActivityTicks, Environment.TickCount64);
            _ = HandleClientStreamAsync(pipeServer, cancellationToken);
        }
    }

    private async Task HandleClientStreamAsync(Stream stream, CancellationToken cancellationToken)
    {
        await using (stream)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                SetupIpcRequest? request;
                try
                {
                    request = await SetupIpcFraming.ReadFrameAsync<SetupIpcRequest>(stream, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Closing IPC stream after frame read error.");
                    break;
                }

                if (request == null)
                {
                    break;
                }

                Interlocked.Exchange(ref _lastActivityTicks, Environment.TickCount64);
                var response = await _dispatcher.DispatchAsync(request, AuthToken, cancellationToken);
                await SetupIpcFraming.WriteFrameAsync(stream, response, cancellationToken);
            }
        }

        if (_endpointOptions.ExitAfterClientDisconnect && _cts != null && !_cts.IsCancellationRequested)
        {
            try
            {
                _unixListenerSocket?.Dispose();
                await _cts.CancelAsync();
            }
            catch
            {
                // Ignore shutdown race.
            }
        }
    }

    private async Task MonitorIdleTimeoutAsync(TimeSpan timeout, CancellationTokenSource cts)
    {
        try
        {
            while (!cts.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), cts.Token);
                if (HasIdleTimedOut())
                {
                    _unixListenerSocket?.Dispose();
                    await cts.CancelAsync();
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on normal shutdown.
        }
    }

    private bool HasIdleTimedOut()
    {
        if (!_endpointOptions.IdleShutdownTimeout.HasValue)
        {
            return false;
        }

        var elapsedMs = Environment.TickCount64 - Interlocked.Read(ref _lastActivityTicks);
        return elapsedMs >= _endpointOptions.IdleShutdownTimeout.Value.TotalMilliseconds;
    }

    private static NamedPipeServerStream CreateSecuredNamedPipeServer(string pipeName)
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                var pipeSecurity = new PipeSecurity();
                var currentUser = WindowsIdentity.GetCurrent().User;
                if (currentUser != null)
                {
                    pipeSecurity.AddAccessRule(new PipeAccessRule(
                        currentUser,
                        PipeAccessRights.FullControl,
                        AccessControlType.Allow));
                }

                var adminsSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                pipeSecurity.AddAccessRule(new PipeAccessRule(
                    adminsSid,
                    PipeAccessRights.ReadWrite,
                    AccessControlType.Allow));

                return NamedPipeServerStreamAcl.Create(
                    pipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    inBufferSize: 0,
                    outBufferSize: 0,
                    pipeSecurity);
            }
            catch
            {
                // Fallback when running under constrained sandbox token without ACL query rights.
            }
        }

        return new NamedPipeServerStream(
            pipeName,
            PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
    }

    private static async Task<string> LoadOrCreateTokenFileAsync(
        string tokenFilePath,
        CancellationToken cancellationToken)
    {
        if (File.Exists(tokenFilePath))
        {
            var existing = (await File.ReadAllTextAsync(tokenFilePath, cancellationToken)).Trim();
            if (existing.Length >= 32)
            {
                TryRestrictFilePermissions(tokenFilePath);
                return existing;
            }
        }

        var tokenBytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToHexString(tokenBytes).ToLowerInvariant();
        await File.WriteAllTextAsync(tokenFilePath, token, Encoding.ASCII, cancellationToken);
        TryRestrictFilePermissions(tokenFilePath);
        return token;
    }

    private static void TryRestrictFilePermissions(string filePath)
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                var fileInfo = new FileInfo(filePath);
                var security = new FileSecurity();
                security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);

                var currentUser = WindowsIdentity.GetCurrent().User;
                if (currentUser != null)
                {
                    security.AddAccessRule(new FileSystemAccessRule(
                        currentUser,
                        FileSystemRights.FullControl,
                        AccessControlType.Allow));
                }

                var adminsSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                security.AddAccessRule(new FileSystemAccessRule(
                    adminsSid,
                    FileSystemRights.FullControl,
                    AccessControlType.Allow));

                fileInfo.SetAccessControl(security);
            }
            catch
            {
                // Ignore ACL restriction errors in constrained environments.
            }

            return;
        }

        try
        {
            File.SetUnixFileMode(filePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch
        {
            // Ignore filesystems without POSIX chmod support.
        }
    }

    public static string ComputeDeterministicPipeName(string dataDirectory)
    {
        var normalized = Path.GetFullPath(dataDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (OperatingSystem.IsWindows())
        {
            normalized = normalized.ToLowerInvariant();
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))[..16].ToLowerInvariant();
        return $"gsx-setup-{hash}";
    }

    public static string ResolveUnixSocketPath(string dataDirectory)
    {
        var candidate = Path.Combine(dataDirectory, SetupConsts.UnixSocketFileName);
        // Unix sun_path limit is 104 bytes on macOS and 108 bytes on Linux.
        if (Encoding.UTF8.GetByteCount(candidate) <= 96)
        {
            return candidate;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(dataDirectory))))[..16].ToLowerInvariant();
        return Path.Combine(Path.GetTempPath(), $"gsx-setup-{Environment.UserName}", $"{hash}.sock");
    }

    private static string? ResolveEntryHostAssemblyPath()
    {
        var entry = Assembly.GetEntryAssembly();
        if (entry == null || string.IsNullOrWhiteSpace(entry.Location))
        {
            return null;
        }

        return Path.GetFullPath(entry.Location);
    }

    private void CleanupUnixSocketFile()
    {
        if (string.IsNullOrWhiteSpace(_unixSocketPathToClean))
        {
            return;
        }

        try
        {
            if (File.Exists(_unixSocketPathToClean))
            {
                File.Delete(_unixSocketPathToClean);
            }
        }
        catch
        {
            // Ignore cleanup failure during shutdown.
        }
    }
}

public class SetupIpcHostedService : IHostedService
{
    private readonly ISetupDataDirectoryResolver _directoryResolver;
    private readonly SetupIpcRequestDispatcher _dispatcher;
    private readonly IOptions<SetupOptions> _options;
    private readonly SetupIpcEndpointOptions _endpointOptions;
    private readonly ILogger<SetupIpcServer> _serverLogger;

    private SetupIpcServer? _server;

    public SetupIpcHostedService(
        ISetupDataDirectoryResolver directoryResolver,
        SetupIpcRequestDispatcher dispatcher,
        IOptions<SetupOptions> options,
        SetupIpcEndpointOptions endpointOptions,
        ILogger<SetupIpcServer> serverLogger)
    {
        _directoryResolver = directoryResolver;
        _dispatcher = dispatcher;
        _options = options;
        _endpointOptions = endpointOptions;
        _serverLogger = serverLogger;
    }

    public SetupIpcServer? ActiveServer => _server;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.Value.EnableIpcServer)
        {
            return;
        }

        _server = new SetupIpcServer(
            _directoryResolver,
            _dispatcher,
            _options,
            _endpointOptions,
            _serverLogger);

        await _server.StartAsync(cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_server != null)
        {
            await _server.StopAsync(cancellationToken);
            await _server.DisposeAsync();
            _server = null;
        }
    }
}
