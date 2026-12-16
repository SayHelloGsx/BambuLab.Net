using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Localization;
using Gsx.BambuLabPrinter.Notifications;
using Gsx.BambuLabPrinter.Notifications.Email;
using Microsoft.Extensions.Localization;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace Gsx.BambuLabPrinter;

public class EmailNotificationProvider_Tests : BambuLabPrinterApplicationTestBase<BambuLabPrinterApplicationTestModule>
{
    [Fact]
    public async Task EmailProvider_IsRegistered_And_ExposesLocalizedParameters()
    {
        var resolver = GetRequiredService<IBambuNotificationProviderResolver>();
        var localizer = GetRequiredService<IStringLocalizer<BambuLabPrinterResource>>();

        var provider = resolver.Find(EmailNotificationProvider.ProviderName);
        provider.ShouldNotBeNull();
        provider!.SupportsCustomContent.ShouldBeTrue();
        provider.GetDisplayName(localizer).ShouldNotBeNullOrWhiteSpace();
        provider.GetDescription(localizer).ShouldNotBeNullOrWhiteSpace();

        var parameters = await provider.GetParametersAsync(Guid.NewGuid(), localizer);
        parameters.Count.ShouldBe(2);

        var toParam = parameters.Single(p => p.Key == EmailNotificationProvider.ToParameterKey);
        toParam.IsRequired.ShouldBeTrue();
        toParam.IsSecret.ShouldBeFalse();
        toParam.InputType.ShouldBe("text");

        var subjectParam = parameters.Single(p => p.Key == EmailNotificationProvider.SubjectParameterKey);
        subjectParam.IsRequired.ShouldBeFalse();
        subjectParam.IsSecret.ShouldBeFalse();
    }

    [Fact]
    public async Task SendAsync_ShouldSendToMultipleRecipients_WithDefaultAndCustomSubject()
    {
        var resolver = GetRequiredService<IBambuNotificationProviderResolver>();
        var sink = GetRequiredService<CapturingEmailSender>();
        while (sink.Messages.TryDequeue(out _)) { }

        var provider = resolver.GetRequired(EmailNotificationProvider.ProviderName);

        await provider.SendAsync(new PrinterNotificationContext
        {
            DeviceId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            DeviceName = "Studio X1C",
            Serial = "00M09A000000001",
            TriggerState = PrinterNotificationTriggerState.Finish,
            TriggerStateDisplayName = "Print Finished (FINISH)",
            RenderedContent = "[Studio X1C] Print finished: benchy.3mf",
            IsTest = true,
            Parameters = new Dictionary<string, string>
            {
                [EmailNotificationProvider.ToParameterKey] = "a@example.com, b@example.com; A@example.com"
            }
        });

        var sent = sink.Messages.ToList();
        sent.Count.ShouldBe(2);
        sent.Select(m => m.To).ShouldBe(new[] { "a@example.com", "b@example.com" });
        sent.All(m => m.IsBodyHtml == false).ShouldBeTrue();
        sent.All(m => m.Subject == "[TEST] [Studio X1C] Print Finished (FINISH)").ShouldBeTrue();
        sent.All(m => m.Body == "[Studio X1C] Print finished: benchy.3mf").ShouldBeTrue();

        while (sink.Messages.TryDequeue(out _)) { }

        await provider.SendAsync(new PrinterNotificationContext
        {
            DeviceId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            DeviceName = "Studio X1C",
            Serial = "00M09A000000001",
            TriggerState = PrinterNotificationTriggerState.Pause,
            TriggerStateDisplayName = "Print Paused (PAUSE)",
            RenderedContent = "Printer paused",
            IsTest = false,
            Parameters = new Dictionary<string, string>
            {
                [EmailNotificationProvider.ToParameterKey] = "notify@example.com",
                [EmailNotificationProvider.SubjectParameterKey] = "Custom Alert Subject"
            }
        });

        var second = sink.Messages.Single();
        second.To.ShouldBe("notify@example.com");
        second.Subject.ShouldBe("Custom Alert Subject");
        second.Body.ShouldBe("Printer paused");
        second.IsBodyHtml.ShouldBeFalse();
    }

    [Fact]
    public async Task SendAsync_ShouldThrowBusinessException_WhenRecipientMissingOrInvalid()
    {
        var resolver = GetRequiredService<IBambuNotificationProviderResolver>();
        var provider = resolver.GetRequired(EmailNotificationProvider.ProviderName);

        var missingEx = await Should.ThrowAsync<BusinessException>(() =>
            provider.SendAsync(new PrinterNotificationContext
            {
                DeviceName = "Studio X1C",
                TriggerState = PrinterNotificationTriggerState.Finish,
                TriggerStateDisplayName = "Finish",
                Parameters = new Dictionary<string, string>()
            }));
        missingEx.Code.ShouldBe(EmailNotificationErrorCodes.RecipientRequired);

        var invalidEx = await Should.ThrowAsync<BusinessException>(() =>
            provider.SendAsync(new PrinterNotificationContext
            {
                DeviceName = "Studio X1C",
                TriggerState = PrinterNotificationTriggerState.Finish,
                TriggerStateDisplayName = "Finish",
                Parameters = new Dictionary<string, string>
                {
                    [EmailNotificationProvider.ToParameterKey] = "not-an-email"
                }
            }));
        invalidEx.Code.ShouldBe(EmailNotificationErrorCodes.InvalidRecipientEmail);
        invalidEx.Data["Email"].ShouldBe("not-an-email");
    }
}
