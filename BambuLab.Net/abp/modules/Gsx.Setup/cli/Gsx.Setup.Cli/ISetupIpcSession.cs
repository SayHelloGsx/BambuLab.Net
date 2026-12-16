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
