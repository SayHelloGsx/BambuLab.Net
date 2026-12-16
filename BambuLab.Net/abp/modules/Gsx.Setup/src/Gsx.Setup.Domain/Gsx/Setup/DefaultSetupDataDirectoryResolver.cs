using System;
using System.IO;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Gsx.Setup;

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
