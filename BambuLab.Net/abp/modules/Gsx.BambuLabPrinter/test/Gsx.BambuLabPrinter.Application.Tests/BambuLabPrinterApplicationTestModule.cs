using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk;
using BambuLab.Sdk.Camera;
using BambuLab.Sdk.Ftp;
using BambuLab.Sdk.Http;
using BambuLab.Sdk.Models;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Notifications.Email;
using Gsx.BambuLabPrinter.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.Emailing;
using Volo.Abp.Modularity;

namespace Gsx.BambuLabPrinter;

[DependsOn(
    typeof(BambuLabPrinterApplicationModule),
    typeof(BambuLabPrinterNotificationsEmailModule),
    typeof(BambuLabPrinterDomainTestModule)
)]
public class BambuLabPrinterApplicationTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<BambuLabPrinterOptions>(options =>
        {
            options.EnableBackgroundWorker = false;
            options.IdleSessionTimeoutMinutes = 5;
        });

        context.Services.AddSingleton<ManualTestTimeProvider>();
        context.Services.Replace(ServiceDescriptor.Singleton<TimeProvider>(sp => sp.GetRequiredService<ManualTestTimeProvider>()));
        context.Services.AddSingleton<CapturedBambuHttpLogSink>();
        context.Services.AddSingleton<CapturedPrinterNotificationSink>();
        context.Services.AddSingleton<CapturingEmailSender>();
        context.Services.Replace(ServiceDescriptor.Singleton<IEmailSender>(sp => sp.GetRequiredService<CapturingEmailSender>()));
        context.Services.AddTransient<IBambuNotificationProvider, CapturingConsoleNotificationProvider>();
        context.Services.AddTransient<IBambuNotificationProvider, FixedBuzzFakeNotificationProvider>();
        context.Services.Replace(ServiceDescriptor.Singleton<IBambuCloudClientFactory, FakeBambuCloudClientFactory>());
        context.Services.Replace(ServiceDescriptor.Singleton<IBambuPrinterClientFactory, FakeBambuPrinterClientFactory>());
    }
}
