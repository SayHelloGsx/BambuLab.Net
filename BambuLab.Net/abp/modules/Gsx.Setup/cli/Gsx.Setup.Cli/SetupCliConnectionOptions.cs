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
