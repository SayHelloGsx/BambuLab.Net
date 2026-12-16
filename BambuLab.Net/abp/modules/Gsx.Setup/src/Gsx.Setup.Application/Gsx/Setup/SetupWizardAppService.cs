using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Uow;

namespace Gsx.Setup;

[AllowAnonymous]
[DisableAuditing]
[RemoteService(false)]
[UnitOfWork(IsDisabled = true)]
public class SetupWizardAppService : SetupAppServiceBase, ISetupWizardAppService
{
    private readonly SetupManager _setupManager;

    public SetupWizardAppService(SetupManager setupManager)
    {
        _setupManager = setupManager;
    }

    public virtual async Task<SetupRuntimeStatusDto> GetStatusAsync(
        CancellationToken cancellationToken = default)
    {
        var token = cancellationToken == default ? CancellationTokenProvider.Token : cancellationToken;
        var model = await _setupManager.GetStatusAsync(token);
        var dto = ObjectMapper.Map<SetupRuntimeStatusModel, SetupRuntimeStatusDto>(model);

        if (dto.IsInitialized)
        {
            // Redact internal diagnostics on public status checks once initialized.
            dto.ConcurrencyStamp = string.Empty;
            dto.SafeModeReason = null;
            dto.IsDegradedSafeMode = false;
        }

        return dto;
    }

    public virtual async Task<SetupSchemaSnapshotDto> GetSchemaAsync(
        CancellationToken cancellationToken = default)
    {
        var token = cancellationToken == default ? CancellationTokenProvider.Token : cancellationToken;
        var snapshot = await _setupManager.GetSchemaAsync(SetupExecutionChannel.WebWizard, token);
        return ObjectMapper.Map<SetupSchemaSnapshotModel, SetupSchemaSnapshotDto>(snapshot);
    }

    public virtual async Task<SetupValidationResultDto> ValidateStepAsync(
        ValidateSetupStepInputDto input,
        CancellationToken cancellationToken = default)
    {
        var token = cancellationToken == default ? CancellationTokenProvider.Token : cancellationToken;
        var result = await _setupManager.ValidateStepAsync(
            SetupExecutionChannel.WebWizard,
            input.StepId,
            input.Values,
            token);

        return ObjectMapper.Map<SetupValidationResultModel, SetupValidationResultDto>(result);
    }

    public virtual async Task<SetupStepExecutionResultDto> ApplyStepAsync(
        ApplySetupStepInputDto input,
        CancellationToken cancellationToken = default)
    {
        var token = cancellationToken == default ? CancellationTokenProvider.Token : cancellationToken;
        var result = await _setupManager.ApplyStepAsync(
            SetupExecutionChannel.WebWizard,
            input.StepId,
            input.ConcurrencyStamp,
            input.Values,
            input.CompleteSetupAfterApply,
            token);

        return ObjectMapper.Map<SetupStepExecutionResultModel, SetupStepExecutionResultDto>(result);
    }

    public virtual async Task<SetupRuntimeStatusDto> CompleteSetupAsync(
        CompleteSetupInputDto input,
        CancellationToken cancellationToken = default)
    {
        var token = cancellationToken == default ? CancellationTokenProvider.Token : cancellationToken;
        var status = await _setupManager.CompleteSetupAsync(
            SetupExecutionChannel.WebWizard,
            input.ConcurrencyStamp,
            token);

        return ObjectMapper.Map<SetupRuntimeStatusModel, SetupRuntimeStatusDto>(status);
    }
}
