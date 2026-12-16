using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;

namespace Gsx.Setup.Cli;

public interface ISetupIpcSession : IAsyncDisposable
{
    bool IsOfflineHeadless { get; }

    string EndpointDescription { get; }

    Task<SetupIpcResponse> SendAsync(SetupIpcRequest request, CancellationToken cancellationToken = default);

    Task WaitForReloadAsync(CancellationToken cancellationToken = default);
}

public sealed class SetupCliConnectionOptions
{
    public string? HostDirectory { get; set; }

    public string? HostAssemblyPath { get; set; }

    public string? ExplicitTransport { get; set; }

    public string? ExplicitAddress { get; set; }

    public string? ExplicitAuthToken { get; set; }

    public string DataDirectoryName { get; set; } = "App_Data";

    public string Culture { get; set; } = "zh-Hans";

    public bool AllowOfflineFallback { get; set; } = true;
}

public sealed class SetupIpcClientSession : ISetupIpcSession
{
    private readonly SetupCliConnectionOptions _options;
    private Stream? _stream;
    private Socket? _unixSocket;
    private Process? _headlessProcess;
    private string _transport = string.Empty;
    private string _address = string.Empty;
    private string _authToken = string.Empty;

    private SetupIpcClientSession(SetupCliConnectionOptions options)
    {
        _options = options;
    }

    public bool IsOfflineHeadless => _headlessProcess != null;

    public string EndpointDescription => $"{_transport}:{_address}";

    public static async Task<SetupIpcClientSession> ConnectAsync(
        SetupCliConnectionOptions options,
        CancellationToken cancellationToken = default)
    {
        var session = new SetupIpcClientSession(options);
        await session.EstablishConnectionAsync(cancellationToken);
        return session;
    }

    public async Task<SetupIpcResponse> SendAsync(
        SetupIpcRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_stream == null)
        {
            throw new InvalidOperationException("IPC session is not connected.");
        }

        request.AuthToken = _authToken;
        request.Culture ??= _options.Culture;

        await SetupIpcFraming.WriteFrameAsync(_stream, request, cancellationToken);
        var response = await SetupIpcFraming.ReadFrameAsync<SetupIpcResponse>(_stream, cancellationToken);
        if (response == null)
        {
            throw new IOException("Host closed the setup IPC connection unexpectedly.");
        }

        return response;
    }

    public async Task WaitForReloadAsync(CancellationToken cancellationToken = default)
    {
        await CloseTransportOnlyAsync();
        await Task.Delay(750, cancellationToken);

        var deadline = DateTime.UtcNow.AddSeconds(35);
        Exception? lastError = null;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await TryConnectStreamAsync(_transport, _address, TimeSpan.FromSeconds(2), cancellationToken);
                // Re-read token in case host rotated or updated manifest.
                var refreshedToken = TryReadTokenFromHostDir();
                if (!string.IsNullOrWhiteSpace(refreshedToken) && !IsOfflineHeadless)
                {
                    _authToken = refreshedToken!;
                }

                var ping = await SendAsync(new SetupIpcRequest
                {
                    Command = SetupIpcCommandNames.GetStatus
                }, cancellationToken);

                if (ping.Succeeded && ping.Status != null && !ping.Status.PendingHostReload)
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                lastError = ex;
                await CloseTransportOnlyAsync();
            }

            await Task.Delay(500, cancellationToken);
        }

        throw new TimeoutException(
            $"Timed out waiting for host container reload to complete. Last error: {lastError?.Message}");
    }

    public async ValueTask DisposeAsync()
    {
        await CloseTransportOnlyAsync();

        if (_headlessProcess != null)
        {
            try
            {
                if (!_headlessProcess.HasExited)
                {
                    await _headlessProcess.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);
                }
            }
            catch
            {
                try
                {
                    if (!_headlessProcess.HasExited)
                    {
                        _headlessProcess.Kill(entireProcessTree: true);
                    }
                }
                catch
                {
                    // Ignore process cleanup error.
                }
            }
            finally
            {
                _headlessProcess.Dispose();
                _headlessProcess = null;
            }
        }
    }

    private async Task EstablishConnectionAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_options.ExplicitAddress) &&
            !string.IsNullOrWhiteSpace(_options.ExplicitAuthToken))
        {
            _transport = !string.IsNullOrWhiteSpace(_options.ExplicitTransport)
                ? _options.ExplicitTransport!
                : (OperatingSystem.IsWindows()
                    ? SetupIpcTransportNames.NamedPipe
                    : SetupIpcTransportNames.UnixDomainSocket);
            _address = _options.ExplicitAddress!;
            _authToken = _options.ExplicitAuthToken!;

            await TryConnectStreamAsync(_transport, _address, TimeSpan.FromSeconds(3), cancellationToken);
            return;
        }

        var hostDir = ResolveHostDirectory();
        var dataDir = Path.Combine(hostDir, _options.DataDirectoryName);
        var manifestPath = Path.Combine(dataDir, "setup-endpoint.json");
        SetupEndpointManifest? manifest = null;

        if (File.Exists(manifestPath))
        {
            var bytes = await File.ReadAllBytesAsync(manifestPath, cancellationToken);
            manifest = JsonSerializer.Deserialize<SetupEndpointManifest>(bytes, SetupJsonSerializer.Options);
        }

        if (manifest != null &&
            !string.IsNullOrWhiteSpace(manifest.Address) &&
            File.Exists(manifest.TokenFilePath))
        {
            try
            {
                _transport = manifest.Transport;
                _address = manifest.Address;
                _authToken = (await File.ReadAllTextAsync(manifest.TokenFilePath, cancellationToken)).Trim();

                await TryConnectStreamAsync(_transport, _address, TimeSpan.FromSeconds(1.5), cancellationToken);
                var ping = await SendAsync(new SetupIpcRequest
                {
                    Command = SetupIpcCommandNames.Ping
                }, cancellationToken);

                if (ping.Succeeded)
                {
                    return;
                }
            }
            catch
            {
                await CloseTransportOnlyAsync();
            }
        }

        if (!_options.AllowOfflineFallback)
        {
            throw new InvalidOperationException(
                $"Could not connect to a running host IPC endpoint under '{hostDir}', and offline fallback is disabled.");
        }

        await StartOfflineHeadlessSessionAsync(hostDir, manifest, cancellationToken);
    }

    private async Task StartOfflineHeadlessSessionAsync(
        string hostDir,
        SetupEndpointManifest? manifest,
        CancellationToken cancellationToken)
    {
        var hostDll = ResolveHostAssemblyPath(hostDir, manifest);
        if (string.IsNullOrWhiteSpace(hostDll) || !File.Exists(hostDll))
        {
            throw new FileNotFoundException(
                $"No running host IPC server was detected in '{hostDir}', and no host assembly (.dll) could be found for offline mode. Specify --host-dir or --host-dll.");
        }

        _transport = OperatingSystem.IsWindows()
            ? SetupIpcTransportNames.NamedPipe
            : SetupIpcTransportNames.UnixDomainSocket;

        var randomSuffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        _address = _transport == SetupIpcTransportNames.NamedPipe
            ? $"gsx-setup-headless-{randomSuffix}"
            : Path.Combine(Path.GetTempPath(), $"gsx-hl-{randomSuffix}.sock");

        _authToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

        var workingDir = manifest?.ContentRootPath;
        if (string.IsNullOrWhiteSpace(workingDir) || !Directory.Exists(workingDir))
        {
            workingDir = hostDir;
        }

        var psi = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add(hostDll);
        psi.ArgumentList.Add("--setup-headless");
        psi.ArgumentList.Add("--setup-ipc-address");
        psi.ArgumentList.Add(_address);
        psi.ArgumentList.Add("--setup-ipc-token");
        psi.ArgumentList.Add(_authToken);

        _headlessProcess = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start headless dotnet host worker.");

        var stderrBuffer = new StringBuilder();
        _headlessProcess.ErrorDataReceived += (_, e) =>
        {
            if (e.Data != null)
            {
                lock (stderrBuffer)
                {
                    stderrBuffer.AppendLine(e.Data);
                }
            }
        };
        _headlessProcess.BeginErrorReadLine();
        _headlessProcess.BeginOutputReadLine();

        var deadline = DateTime.UtcNow.AddSeconds(25);
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_headlessProcess.HasExited)
            {
                string errText;
                lock (stderrBuffer)
                {
                    errText = stderrBuffer.ToString();
                }

                throw new InvalidOperationException(
                    $"Offline headless host exited unexpectedly with code {_headlessProcess.ExitCode}. {errText}".Trim());
            }

            try
            {
                await TryConnectStreamAsync(_transport, _address, TimeSpan.FromMilliseconds(500), cancellationToken);
                var ping = await SendAsync(new SetupIpcRequest
                {
                    Command = SetupIpcCommandNames.Ping
                }, cancellationToken);

                if (ping.Succeeded)
                {
                    return;
                }
            }
            catch
            {
                await CloseTransportOnlyAsync();
            }

            await Task.Delay(250, cancellationToken);
        }

        throw new TimeoutException("Timed out waiting for offline headless setup worker to initialize.");
    }

    private async Task TryConnectStreamAsync(
        string transport,
        string address,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (string.Equals(transport, SetupIpcTransportNames.NamedPipe, StringComparison.OrdinalIgnoreCase))
        {
            var pipe = new NamedPipeClientStream(".", address, PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await pipe.ConnectAsync((int)timeout.TotalMilliseconds, cancellationToken);
                _stream = pipe;
                return;
            }
            catch
            {
                await pipe.DisposeAsync();
                throw;
            }
        }

        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectCts.CancelAfter(timeout);
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(address), connectCts.Token);
            _unixSocket = socket;
            _stream = new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private async Task CloseTransportOnlyAsync()
    {
        if (_stream != null)
        {
            try
            {
                await _stream.DisposeAsync();
            }
            catch
            {
                // Ignore stream close errors.
            }
            _stream = null;
        }

        if (_unixSocket != null)
        {
            try
            {
                _unixSocket.Dispose();
            }
            catch
            {
                // Ignore socket close errors.
            }
            _unixSocket = null;
        }
    }

    private string ResolveHostDirectory()
    {
        if (!string.IsNullOrWhiteSpace(_options.HostDirectory))
        {
            return Path.GetFullPath(_options.HostDirectory);
        }

        if (!string.IsNullOrWhiteSpace(_options.HostAssemblyPath))
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(_options.HostAssemblyPath));
            if (!string.IsNullOrWhiteSpace(dir))
            {
                return dir;
            }
        }

        return Directory.GetCurrentDirectory();
    }

    private string? TryReadTokenFromHostDir()
    {
        try
        {
            var hostDir = ResolveHostDirectory();
            var tokenPath = Path.Combine(hostDir, _options.DataDirectoryName, "setup.ipc.token");
            if (File.Exists(tokenPath))
            {
                return File.ReadAllText(tokenPath).Trim();
            }
        }
        catch
        {
            // Ignore token refresh errors.
        }

        return null;
    }

    private string? ResolveHostAssemblyPath(string hostDir, SetupEndpointManifest? manifest)
    {
        if (!string.IsNullOrWhiteSpace(_options.HostAssemblyPath))
        {
            return Path.GetFullPath(_options.HostAssemblyPath);
        }

        if (!string.IsNullOrWhiteSpace(manifest?.HostAssemblyPath) && File.Exists(manifest.HostAssemblyPath))
        {
            return manifest.HostAssemblyPath;
        }

        // Probe *.runtimeconfig.json in hostDir or bin/Debug|Release/net* to locate the runnable host DLL.
        var searchDirs = new[]
        {
            hostDir,
            Path.Combine(hostDir, "bin", "Release", "net11.0"),
            Path.Combine(hostDir, "bin", "Debug", "net11.0")
        };

        foreach (var dir in searchDirs.Where(Directory.Exists))
        {
            var runtimeConfig = Directory.GetFiles(dir, "*.runtimeconfig.json")
                .FirstOrDefault(f => !f.EndsWith("gsx-setup.runtimeconfig.json", StringComparison.OrdinalIgnoreCase));

            if (runtimeConfig != null)
            {
                var baseName = runtimeConfig[..^".runtimeconfig.json".Length];
                var candidateDll = baseName + ".dll";
                if (File.Exists(candidateDll))
                {
                    return candidateDll;
                }
            }
        }

        return null;
    }
}
