using System;
using System.IO;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Gsx.Setup;

public class DefaultSetupRuntimeDiagnostics : ISetupRuntimeDiagnostics, ISingletonDependency
{
    private readonly object _sync = new();

    public bool IsDegradedSafeMode { get; private set; }

    public string? SafeModeReason { get; private set; }

    public Exception? StartupException { get; private set; }

    public void EnterSafeMode(string reason, Exception? exception = null)
    {
        lock (_sync)
        {
            IsDegradedSafeMode = true;
            SafeModeReason = reason;
            StartupException = exception;
        }
    }

    public void ClearSafeMode()
    {
        lock (_sync)
        {
            IsDegradedSafeMode = false;
            SafeModeReason = null;
            StartupException = null;
        }
    }
}
