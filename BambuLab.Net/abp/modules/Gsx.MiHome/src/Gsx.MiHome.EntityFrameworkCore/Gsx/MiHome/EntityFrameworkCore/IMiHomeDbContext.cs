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

[ConnectionStringName(MiHomeDbProperties.ConnectionStringName)]
public interface IMiHomeDbContext : IEfCoreDbContext
{
    DbSet<MiHomeAccount> MiHomeAccounts { get; }
    DbSet<MiHomeSpeaker> MiHomeSpeakers { get; }
}
