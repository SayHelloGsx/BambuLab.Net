using System;
using System.Collections.Generic;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Localization;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Emailing;

namespace Gsx.BambuLabPrinter.Notifications.Email;

[ExposeServices(typeof(IBambuNotificationProvider), typeof(EmailNotificationProvider))]
public class EmailNotificationProvider : IBambuNotificationProvider, ITransientDependency
{
    public const string ProviderName = "Email";
    public const string ToParameterKey = "To";
    public const string SubjectParameterKey = "Subject";

    private static readonly IReadOnlyList<NotificationProviderParameterDescriptor> Descriptors = new[]
    {
        new NotificationProviderParameterDescriptor(
            ToParameterKey,
            "Notification:Param:EmailTo",
            "Notification:Param:EmailToPlaceholder",
            IsRequired: true,
            IsSecret: false),
        new NotificationProviderParameterDescriptor(
            SubjectParameterKey,
            "Notification:Param:EmailSubject",
            "Notification:Param:EmailSubjectPlaceholder",
            IsRequired: false,
            IsSecret: false)
    };

    private readonly IEmailSender _emailSender;
    private readonly IStringLocalizer<BambuLabPrinterResource> _localizer;

    public EmailNotificationProvider(
        IEmailSender emailSender,
        IStringLocalizer<BambuLabPrinterResource> localizer)
    {
        _emailSender = emailSender;
        _localizer = localizer;
    }

    public virtual string Name => ProviderName;

    public virtual bool SupportsCustomContent => true;

    public virtual IReadOnlyList<NotificationProviderParameterDescriptor> ParameterDescriptors => Descriptors;

    public virtual string GetDisplayName(IStringLocalizer localizer) =>
        localizer["Notification:Provider:Email"];

    public virtual string? GetDescription(IStringLocalizer localizer) =>
        localizer["Notification:Provider:EmailDesc"];

    public virtual async Task SendAsync(
        PrinterNotificationContext context,
        CancellationToken cancellationToken = default)
    {
        var recipients = ParseRecipients(context.Parameters);
        if (recipients.Count == 0)
        {
            throw new BusinessException(EmailNotificationErrorCodes.RecipientRequired);
        }

        foreach (var recipient in recipients)
        {
            if (!IsValidEmail(recipient))
            {
                throw new BusinessException(EmailNotificationErrorCodes.InvalidRecipientEmail)
                    .WithData("Email", recipient);
            }
        }

        var customSubject = GetParameterValue(context.Parameters, SubjectParameterKey);
        var subject = string.IsNullOrWhiteSpace(customSubject)
            ? $"[{context.DeviceName}] {context.TriggerStateDisplayName}"
            : customSubject.Trim();

        if (context.IsTest)
        {
            subject = $"{_localizer["Notification:Email:TestPrefix"].Value}{subject}";
        }

        var body = string.IsNullOrWhiteSpace(context.RenderedContent)
            ? $"{context.DeviceName} ({context.Serial}) -> {context.TriggerStateDisplayName}"
            : context.RenderedContent!;

        foreach (var recipient in recipients)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _emailSender.SendAsync(recipient, subject, body, isBodyHtml: false);
        }
    }

    public static List<string> ParseRecipients(IReadOnlyDictionary<string, string>? parameters)
    {
        var list = new List<string>();
        var raw = GetParameterValue(parameters, ToParameterKey);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return list;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var token in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (seen.Add(token))
            {
                list.Add(token);
            }
        }

        return list;
    }

    private static string? GetParameterValue(IReadOnlyDictionary<string, string>? parameters, string key)
    {
        if (parameters == null)
        {
            return null;
        }

        foreach (var kv in parameters)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return kv.Value;
            }
        }

        return null;
    }

    private static bool IsValidEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        return MailAddress.TryCreate(email, out var parsed)
            && string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase)
            && parsed.Host.Contains('.');
    }
}
