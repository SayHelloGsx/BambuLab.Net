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

public interface ISetupStateStore
{
    Task<SetupState> GetAsync(CancellationToken cancellationToken = default);

    Task<SetupState> SaveAsync(
        SetupState state,
        string expectedConcurrencyStamp,
        CancellationToken cancellationToken = default);
}
