using Gsx.MiHome.Accounts;
using Gsx.MiHome.Speakers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.Modularity;

namespace Gsx.MiHome.EntityFrameworkCore;

[DependsOn(
    typeof(MiHomeDomainModule),
    typeof(AbpEntityFrameworkCoreModule)
)]
public class MiHomeEntityFrameworkCoreModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddAbpDbContext<MiHomeDbContext>(options =>
        {
            options.AddRepository<MiHomeAccount, EfCoreMiHomeAccountRepository>();
            options.AddRepository<MiHomeSpeaker, EfCoreMiHomeSpeakerRepository>();
        });
    }
}
