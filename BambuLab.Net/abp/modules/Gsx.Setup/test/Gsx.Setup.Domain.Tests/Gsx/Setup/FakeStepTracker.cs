using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Contributors;
using Gsx.Setup.Protocol;
using Gsx.Setup.State;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Xunit;

namespace Gsx.Setup;

public class FakeStepTracker
{
    public Dictionary<string, string?> AppliedFirstStepValues { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string?> AppliedSecondStepValues { get; } = new(StringComparer.OrdinalIgnoreCase);
    public bool TriggerReloadOnFirstStep { get; set; }
}
