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
