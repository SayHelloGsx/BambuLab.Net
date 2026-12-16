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
