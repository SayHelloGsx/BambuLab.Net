using System;
using System.IO;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Gsx.Setup;

public interface ISetupHostReloadCoordinator
{
    bool IsReloadPending { get; }

    void RequestReload(string? reason = null);
}
