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
public class MiHomeDbContext : AbpDbContext<MiHomeDbContext>, IMiHomeDbContext
{
    public DbSet<MiHomeAccount> MiHomeAccounts => Set<MiHomeAccount>();
    public DbSet<MiHomeSpeaker> MiHomeSpeakers => Set<MiHomeSpeaker>();

    public MiHomeDbContext(DbContextOptions<MiHomeDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ConfigureMiHome();
    }
}
