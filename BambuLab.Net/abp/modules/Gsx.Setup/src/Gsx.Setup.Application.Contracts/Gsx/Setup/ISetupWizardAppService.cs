using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Gsx.Setup;

public interface ISetupWizardAppService : IApplicationService
{
    Task<SetupRuntimeStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<SetupSchemaSnapshotDto> GetSchemaAsync(CancellationToken cancellationToken = default);

    Task<SetupValidationResultDto> ValidateStepAsync(
        ValidateSetupStepInputDto input,
        CancellationToken cancellationToken = default);

    Task<SetupStepExecutionResultDto> ApplyStepAsync(
        ApplySetupStepInputDto input,
        CancellationToken cancellationToken = default);

    Task<SetupRuntimeStatusDto> CompleteSetupAsync(
        CompleteSetupInputDto input,
        CancellationToken cancellationToken = default);
}
