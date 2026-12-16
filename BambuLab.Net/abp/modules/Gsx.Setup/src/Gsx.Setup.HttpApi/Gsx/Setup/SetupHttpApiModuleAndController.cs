using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Localization;
using Localization.Resources.AbpUi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.AspNetCore.ExceptionHandling;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Auditing;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;

namespace Gsx.Setup;

[DependsOn(
    typeof(SetupApplicationContractsModule),
    typeof(AbpAspNetCoreMvcModule)
)]
public class SetupHttpApiModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        PreConfigure<IMvcBuilder>(mvcBuilder =>
        {
            mvcBuilder.AddApplicationPartIfNotExists(typeof(SetupHttpApiModule).Assembly);
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpLocalizationOptions>(options =>
        {
            options.Resources
                .Get<SetupResource>()
                .AddBaseTypes(typeof(AbpUiResource));
        });

        Configure<AbpExceptionHttpStatusCodeOptions>(options =>
        {
            options.Map(SetupErrorCodes.AlreadyInitializedWebLocked, HttpStatusCode.Forbidden);
            options.Map(SetupErrorCodes.StepNotFound, HttpStatusCode.NotFound);
            options.Map(SetupErrorCodes.StepNotAllowedOnChannel, HttpStatusCode.Forbidden);
            options.Map(SetupErrorCodes.ValidationFailed, HttpStatusCode.BadRequest);
            options.Map(SetupErrorCodes.RequiredStepsIncomplete, HttpStatusCode.BadRequest);
            options.Map(SetupErrorCodes.StateMutationBusy, HttpStatusCode.Conflict);
            options.Map(SetupErrorCodes.ConcurrencyStampRequired, HttpStatusCode.BadRequest);
        });
    }
}

[Area(SetupRemoteServiceConsts.ModuleName)]
[RemoteService(Name = SetupRemoteServiceConsts.RemoteServiceName)]
[Route("api/setup/wizard")]
[AllowAnonymous]
[DisableAuditing]
public class SetupWizardController : AbpControllerBase, ISetupWizardAppService
{
    private readonly ISetupWizardAppService _wizardAppService;

    public SetupWizardController(ISetupWizardAppService wizardAppService)
    {
        _wizardAppService = wizardAppService;
        LocalizationResource = typeof(SetupResource);
    }

    [HttpGet("status")]
    public virtual Task<SetupRuntimeStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        return _wizardAppService.GetStatusAsync(cancellationToken);
    }

    [HttpGet("schema")]
    public virtual Task<SetupSchemaSnapshotDto> GetSchemaAsync(CancellationToken cancellationToken = default)
    {
        return _wizardAppService.GetSchemaAsync(cancellationToken);
    }

    [HttpPost("validate-step")]
    public virtual Task<SetupValidationResultDto> ValidateStepAsync(
        [FromBody] ValidateSetupStepInputDto input,
        CancellationToken cancellationToken = default)
    {
        return _wizardAppService.ValidateStepAsync(input, cancellationToken);
    }

    [HttpPost("apply-step")]
    public virtual Task<SetupStepExecutionResultDto> ApplyStepAsync(
        [FromBody] ApplySetupStepInputDto input,
        CancellationToken cancellationToken = default)
    {
        return _wizardAppService.ApplyStepAsync(input, cancellationToken);
    }

    [HttpPost("complete")]
    public virtual Task<SetupRuntimeStatusDto> CompleteSetupAsync(
        [FromBody] CompleteSetupInputDto input,
        CancellationToken cancellationToken = default)
    {
        return _wizardAppService.CompleteSetupAsync(input, cancellationToken);
    }
}
