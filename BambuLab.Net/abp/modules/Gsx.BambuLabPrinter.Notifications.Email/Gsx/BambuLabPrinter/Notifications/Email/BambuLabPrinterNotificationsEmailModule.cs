using Gsx.BambuLabPrinter.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp.Emailing;
using Volo.Abp.Localization;
using Volo.Abp.Localization.ExceptionHandling;
using Volo.Abp.Modularity;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.BambuLabPrinter.Notifications.Email;

[DependsOn(
    typeof(BambuLabPrinterApplicationModule),
    typeof(AbpEmailingModule)
)]
public class BambuLabPrinterNotificationsEmailModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpVirtualFileSystemOptions>(options =>
        {
            options.FileSets.AddEmbedded<BambuLabPrinterNotificationsEmailModule>();
        });

        Configure<AbpLocalizationOptions>(options =>
        {
            options.Resources
                .Get<BambuLabPrinterResource>()
                .AddVirtualJson("/Gsx/BambuLabPrinter/Notifications/Email/Localization");
        });

        Configure<AbpExceptionLocalizationOptions>(options =>
        {
            options.MapCodeNamespace("BambuLabPrinterEmail", typeof(BambuLabPrinterResource));
        });

        context.Services.TryAddEnumerable(
            ServiceDescriptor.Transient<IBambuNotificationProvider, EmailNotificationProvider>());
    }
}
