using Volo.Abp.Domain;
using Volo.Abp.Modularity;

namespace Gsx.MiHome;

public static class MiHomeDbProperties
{
    public static string DbTablePrefix { get; set; } = "MiHome";
    public static string? DbSchema { get; set; } = null;
    public const string ConnectionStringName = "MiHome";
}

[DependsOn(
    typeof(AbpDddDomainModule),
    typeof(MiHomeDomainSharedModule)
)]
public class MiHomeDomainModule : AbpModule
{
}
