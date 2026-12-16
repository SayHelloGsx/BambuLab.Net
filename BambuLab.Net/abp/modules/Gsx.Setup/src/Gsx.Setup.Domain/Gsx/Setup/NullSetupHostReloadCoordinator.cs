using System;
using System.IO;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Gsx.Setup;

[Dependency(TryRegister = true)]
public class NullSetupHostReloadCoordinator : ISetupHostReloadCoordinator, ISingletonDependency
{
    public bool IsReloadPending { get; private set; }

    public void RequestReload(string? reason = null)
    {
        IsReloadPending = true;
    }
}
