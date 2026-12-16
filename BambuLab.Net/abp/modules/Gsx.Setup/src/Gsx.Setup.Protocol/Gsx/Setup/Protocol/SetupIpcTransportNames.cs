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

public static class SetupIpcTransportNames
{
    public const string UnixDomainSocket = "UnixDomainSocket";
    public const string NamedPipe = "NamedPipe";
}
