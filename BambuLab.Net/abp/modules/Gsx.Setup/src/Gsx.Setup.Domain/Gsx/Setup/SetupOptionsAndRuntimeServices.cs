using System;
using System.IO;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Gsx.Setup;

public class SetupOptions
{
    public string DataDirectory { get; set; } = SetupConsts.DefaultDataDirectoryName;

    public string? ContentRootPath { get; set; }

    public string? ApplicationName { get; set; }

    public bool EnableWebWizard { get; set; } = true;

    public bool EnableIpcServer { get; set; } = true;

    public TimeSpan StateLockTimeout { get; set; } = TimeSpan.FromSeconds(30);
}

public interface ISetupDataDirectoryResolver
{
    string GetContentRootDirectory();

    string GetDataDirectory();

    string EnsureDataDirectoryExists();
}

public class DefaultSetupDataDirectoryResolver : ISetupDataDirectoryResolver, ISingletonDependency
{
    private readonly SetupOptions _options;

    public DefaultSetupDataDirectoryResolver(IOptions<SetupOptions> options)
    {
        _options = options.Value;
    }

    public virtual string GetContentRootDirectory()
    {
        if (!string.IsNullOrWhiteSpace(_options.ContentRootPath))
        {
            return Path.GetFullPath(_options.ContentRootPath);
        }

        return Directory.GetCurrentDirectory();
    }

    public virtual string GetDataDirectory()
    {
        if (Path.IsPathRooted(_options.DataDirectory))
        {
            return Path.GetFullPath(_options.DataDirectory);
        }

        return Path.GetFullPath(Path.Combine(GetContentRootDirectory(), _options.DataDirectory));
    }

    public virtual string EnsureDataDirectoryExists()
    {
        var dir = GetDataDirectory();
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
            TryRestrictUnixDirectoryPermissions(dir);
        }

        return dir;
    }

    private static void TryRestrictUnixDirectoryPermissions(string directoryPath)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            File.SetUnixFileMode(
                directoryPath,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        catch
        {
            // Ignore filesystem types that do not support chmod (e.g. FAT/mounted shares).
        }
    }
}

public interface ISetupHostReloadCoordinator
{
    bool IsReloadPending { get; }

    void RequestReload(string? reason = null);
}

[Dependency(TryRegister = true)]
public class NullSetupHostReloadCoordinator : ISetupHostReloadCoordinator, ISingletonDependency
{
    public bool IsReloadPending { get; private set; }

    public void RequestReload(string? reason = null)
    {
        IsReloadPending = true;
    }
}

public interface ISetupRuntimeDiagnostics
{
    bool IsDegradedSafeMode { get; }

    string? SafeModeReason { get; }

    Exception? StartupException { get; }

    void EnterSafeMode(string reason, Exception? exception = null);

    void ClearSafeMode();
}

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
