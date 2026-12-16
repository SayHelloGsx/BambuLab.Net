using Gsx.Setup.Localization;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Application;
using Volo.Abp.Application.Services;
using Volo.Abp.Mapperly;
using Volo.Abp.Modularity;
using Volo.Abp.Threading;

namespace Gsx.Setup;

public abstract class SetupAppServiceBase : ApplicationService
{
    protected ICancellationTokenProvider CancellationTokenProvider =>
        LazyServiceProvider.LazyGetRequiredService<ICancellationTokenProvider>();

    protected SetupAppServiceBase()
    {
        LocalizationResource = typeof(SetupResource);
        ObjectMapperContext = typeof(SetupApplicationModule);
    }
}
