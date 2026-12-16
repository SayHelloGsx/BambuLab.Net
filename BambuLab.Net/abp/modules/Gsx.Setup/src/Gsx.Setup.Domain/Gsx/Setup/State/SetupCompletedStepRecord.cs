using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Guids;
using Volo.Abp.Timing;

namespace Gsx.Setup.State;

public sealed class SetupCompletedStepRecord
{
    public string StepId { get; set; } = string.Empty;

    public DateTime CompletedAtUtc { get; set; }

    public string LastAppliedChannel { get; set; } = string.Empty;
}
