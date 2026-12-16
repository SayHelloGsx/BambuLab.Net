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

public static class MiHomeDbContextModelCreatingExtensions
{
    public static void ConfigureMiHome(this ModelBuilder builder)
    {
        Check.NotNull(builder, nameof(builder));

        builder.Entity<MiHomeAccount>(b =>
        {
            b.ToTable(MiHomeDbProperties.DbTablePrefix + "Accounts", MiHomeDbProperties.DbSchema);
            b.ConfigureByConvention();

            b.Property(p => p.XiaomiUserId).IsRequired().HasMaxLength(MiHomeAccountConsts.MaxXiaomiUserIdLength);
            b.Property(p => p.CUserId).HasMaxLength(MiHomeAccountConsts.MaxCUserIdLength);
            b.Property(p => p.DisplayName).IsRequired().HasMaxLength(MiHomeAccountConsts.MaxDisplayNameLength);
            b.Property(p => p.DeviceId).IsRequired().HasMaxLength(MiHomeAccountConsts.MaxDeviceIdLength);
            b.Property(p => p.EncryptedServiceToken).IsRequired().HasMaxLength(MiHomeAccountConsts.MaxEncryptedSecretLength);
            b.Property(p => p.EncryptedSsecurity).IsRequired().HasMaxLength(MiHomeAccountConsts.MaxEncryptedSecretLength);
            b.Property(p => p.EncryptedPassToken).HasMaxLength(MiHomeAccountConsts.MaxEncryptedSecretLength);

            b.HasIndex(p => new { p.TenantId, p.OwnerId, p.XiaomiUserId, p.IsDeleted });
            b.HasIndex(p => new { p.TenantId, p.OwnerId });
        });

        builder.Entity<MiHomeSpeaker>(b =>
        {
            b.ToTable(MiHomeDbProperties.DbTablePrefix + "Speakers", MiHomeDbProperties.DbSchema);
            b.ConfigureByConvention();

            b.Property(p => p.Did).IsRequired().HasMaxLength(MiHomeSpeakerConsts.MaxDidLength);
            b.Property(p => p.Name).IsRequired().HasMaxLength(MiHomeSpeakerConsts.MaxNameLength);
            b.Property(p => p.Model).IsRequired().HasMaxLength(MiHomeSpeakerConsts.MaxModelLength);

            b.HasIndex(p => new { p.TenantId, p.OwnerId, p.Did, p.IsDeleted });
            b.HasIndex(p => new { p.TenantId, p.OwnerId, p.IsEnabled });
            b.HasIndex(p => new { p.TenantId, p.AccountId });
        });
    }
}
