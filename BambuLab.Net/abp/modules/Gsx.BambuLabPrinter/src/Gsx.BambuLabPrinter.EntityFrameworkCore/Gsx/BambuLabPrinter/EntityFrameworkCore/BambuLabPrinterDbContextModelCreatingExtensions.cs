using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Localization.Accounts;
using Gsx.BambuLabPrinter.Localization.Devices;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Users;
using Microsoft.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.Users.EntityFrameworkCore;

namespace Gsx.BambuLabPrinter.EntityFrameworkCore;

public static class BambuLabPrinterDbContextModelCreatingExtensions
{
    public static void ConfigureBambuLabPrinter(this ModelBuilder builder)
    {
        Check.NotNull(builder, nameof(builder));

        builder.Entity<BambuLabPrinterUser>(b =>
        {
            b.ToTable(BambuLabPrinterDbProperties.DbTablePrefix + "Users", BambuLabPrinterDbProperties.DbSchema);
            b.ConfigureByConvention();
            b.ConfigureAbpUser();

            b.HasIndex(p => new { p.TenantId, p.UserName });
            b.HasIndex(p => new { p.TenantId, p.Email });

            b.ApplyObjectExtensionMappings();
        });

        builder.Entity<BambuLabAccount>(b =>
        {
            b.ToTable(BambuLabPrinterDbProperties.DbTablePrefix + "Accounts", BambuLabPrinterDbProperties.DbSchema);
            b.ConfigureByConvention();

            b.Property(p => p.Account).IsRequired().HasMaxLength(BambuLabAccountConsts.MaxAccountLength);
            b.Property(p => p.UserName).IsRequired().HasMaxLength(BambuLabAccountConsts.MaxUserNameLength);
            b.Property(p => p.EncryptedPassword).HasMaxLength(BambuLabAccountConsts.MaxEncryptedSecretLength);
            b.Property(p => p.EncryptedAccessToken).HasMaxLength(BambuLabAccountConsts.MaxEncryptedSecretLength);
            b.Property(p => p.EncryptedRefreshToken).HasMaxLength(BambuLabAccountConsts.MaxEncryptedSecretLength);

            b.HasIndex(p => new { p.TenantId, p.Account, p.CloudType, p.IsDeleted });
            b.HasIndex(p => new { p.TenantId, p.OwnerId });
        });

        builder.Entity<Device>(b =>
        {
            b.ToTable(BambuLabPrinterDbProperties.DbTablePrefix + "Devices", BambuLabPrinterDbProperties.DbSchema);
            b.ConfigureByConvention();

            b.Property(p => p.Name).IsRequired().HasMaxLength(DeviceConsts.MaxNameLength);
            b.Property(p => p.Serial).IsRequired().HasMaxLength(DeviceConsts.MaxSerialLength);
            b.Property(p => p.ModelName).IsRequired().HasMaxLength(DeviceConsts.MaxModelNameLength);
            b.Property(p => p.ProductName).IsRequired().HasMaxLength(DeviceConsts.MaxProductNameLength);
            b.Property(p => p.IpAddress).HasMaxLength(DeviceConsts.MaxIpAddressLength);
            b.Property(p => p.EncryptedAccessCode).HasMaxLength(DeviceConsts.MaxEncryptedAccessCodeLength);

            b.HasMany(p => p.NotificationRules)
                .WithOne()
                .HasForeignKey(r => r.DeviceId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(p => new { p.TenantId, p.Serial, p.IsDeleted });
            b.HasIndex(p => new { p.TenantId, p.OwnerId });
            b.HasIndex(p => new { p.TenantId, p.AccountId });
            b.HasIndex(p => new { p.IsEnabled, p.AutoConnect });
        });

        builder.Entity<DeviceNotificationRule>(b =>
        {
            b.ToTable(BambuLabPrinterDbProperties.DbTablePrefix + "DeviceNotificationRules", BambuLabPrinterDbProperties.DbSchema);
            b.ConfigureByConvention();

            b.Property(p => p.Id).ValueGeneratedNever();
            b.Property(p => p.ProviderName).IsRequired().HasMaxLength(DeviceNotificationConsts.MaxProviderNameLength);
            b.Property(p => p.CustomTemplate).HasMaxLength(DeviceNotificationConsts.MaxCustomTemplateLength);
            b.Property(p => p.ParametersJson).HasMaxLength(DeviceNotificationConsts.MaxParametersJsonLength);
            b.Property(p => p.CultureName).HasMaxLength(DeviceNotificationConsts.MaxCultureNameLength);
            b.Property(p => p.ActiveScheduleCron).HasMaxLength(DeviceNotificationConsts.MaxActiveScheduleCronLength);
            b.Property(p => p.TimeZoneId).HasMaxLength(DeviceNotificationConsts.MaxTimeZoneIdLength);
            b.Property(p => p.ProgressThresholds).HasMaxLength(DeviceNotificationConsts.MaxProgressThresholdsLength);

            b.HasIndex(p => new { p.DeviceId, p.TriggerState, p.ProviderName }).IsUnique();
        });
    }
}
