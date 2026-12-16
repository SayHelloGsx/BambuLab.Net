using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Gsx.Setup.State;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Settings;

namespace Gsx.Setup.Hosting;

public sealed class HostLifecycleReloadCoordinator : ISetupHostReloadCoordinator
{
    private readonly object _sync = new();
    private IHostApplicationLifetime? _lifetime;
    private string? _reloadReason;

    public bool IsReloadPending { get; private set; }

    public string? ReloadReason => _reloadReason;

    public void AttachLifetime(IHostApplicationLifetime lifetime)
    {
        lock (_sync)
        {
            _lifetime = lifetime;
        }
    }

    public void RequestReload(string? reason = null)
    {
        IHostApplicationLifetime? lifetime;
        lock (_sync)
        {
            if (IsReloadPending)
            {
                return;
            }

            IsReloadPending = true;
            _reloadReason = reason;
            lifetime = _lifetime;
        }

        if (lifetime != null)
        {
            // Allow current HTTP or IPC response frame to flush before stopping the host container.
            _ = Task.Run(async () =>
            {
                await Task.Delay(250);
                try
                {
                    lifetime.StopApplication();
                }
                catch
                {
                    // Ignore if application is already stopping.
                }
            });
        }
    }
}
