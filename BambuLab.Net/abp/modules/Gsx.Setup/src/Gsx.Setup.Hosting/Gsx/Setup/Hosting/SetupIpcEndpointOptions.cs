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
