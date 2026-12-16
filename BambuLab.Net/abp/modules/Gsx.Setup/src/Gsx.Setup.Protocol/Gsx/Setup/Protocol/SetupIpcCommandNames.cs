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

public static class SetupIpcCommandNames
{
    public const string Ping = "ping";
    public const string GetStatus = "get-status";
    public const string GetSchema = "get-schema";
    public const string ValidateStep = "validate-step";
    public const string ApplyStep = "apply-step";
    public const string CompleteSetup = "complete-setup";
    public const string ReloadHost = "reload-host";
}
