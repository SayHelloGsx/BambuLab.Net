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
