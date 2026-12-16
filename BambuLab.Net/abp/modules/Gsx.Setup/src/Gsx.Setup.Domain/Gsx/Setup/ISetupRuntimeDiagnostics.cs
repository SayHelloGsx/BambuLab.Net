using System;
using System.IO;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Gsx.Setup;

public interface ISetupRuntimeDiagnostics
{
    bool IsDegradedSafeMode { get; }

    string? SafeModeReason { get; }

    Exception? StartupException { get; }

    void EnterSafeMode(string reason, Exception? exception = null);

    void ClearSafeMode();
}
