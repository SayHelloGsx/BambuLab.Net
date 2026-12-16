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

public sealed class SetupIpcRequest
{
    public string RequestId { get; set; } = Guid.NewGuid().ToString("N");

    public string AuthToken { get; set; } = string.Empty;

    public string? Culture { get; set; }

    public string Command { get; set; } = string.Empty;

    public string? StepId { get; set; }

    public string? ConcurrencyStamp { get; set; }

    public Dictionary<string, string?>? Values { get; set; }

    public bool CompleteAfterApply { get; set; }
}
