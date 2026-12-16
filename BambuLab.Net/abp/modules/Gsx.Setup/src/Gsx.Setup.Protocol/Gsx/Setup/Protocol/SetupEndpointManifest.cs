using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Gsx.Setup.Protocol;

public sealed class SetupEndpointManifest
{
    public string Transport { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string TokenFilePath { get; set; } = string.Empty;

    public string? HostAssemblyPath { get; set; }

    public string ContentRootPath { get; set; } = string.Empty;

    public string DataDirectory { get; set; } = string.Empty;

    public string? ApplicationName { get; set; }

    public int ProcessId { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
