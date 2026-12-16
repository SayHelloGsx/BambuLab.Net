using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Mail;
using System.Threading.Tasks;
using Volo.Abp.Emailing;

namespace Gsx.BambuLabPrinter;

public sealed record CapturedEmailMessage(
    string To,
    string? Subject,
    string? Body,
    bool IsBodyHtml);

public sealed class CapturingEmailSender : IEmailSender
{
    public ConcurrentQueue<CapturedEmailMessage> Messages { get; } = new();

    public Task SendAsync(
        string to,
        string? subject,
        string? body,
        bool isBodyHtml = true,
        AdditionalEmailSendingArgs? additionalEmailSendingArgs = null)
    {
        Messages.Enqueue(new CapturedEmailMessage(to, subject, body, isBodyHtml));
        return Task.CompletedTask;
    }

    public Task SendAsync(
        string from,
        string to,
        string? subject,
        string? body,
        bool isBodyHtml = true,
        AdditionalEmailSendingArgs? additionalEmailSendingArgs = null)
    {
        Messages.Enqueue(new CapturedEmailMessage(to, subject, body, isBodyHtml));
        return Task.CompletedTask;
    }

    public Task SendAsync(MailMessage mail, bool normalize = true)
    {
        Messages.Enqueue(new CapturedEmailMessage(mail.To.ToString(), mail.Subject, mail.Body, mail.IsBodyHtml));
        return Task.CompletedTask;
    }

    public Task QueueAsync(
        string to,
        string? subject,
        string? body,
        bool isBodyHtml = true,
        AdditionalEmailSendingArgs? additionalEmailSendingArgs = null)
    {
        Messages.Enqueue(new CapturedEmailMessage(to, subject, body, isBodyHtml));
        return Task.CompletedTask;
    }

    public Task QueueAsync(
        string from,
        string to,
        string? subject,
        string? body,
        bool isBodyHtml = true,
        AdditionalEmailSendingArgs? additionalEmailSendingArgs = null)
    {
        Messages.Enqueue(new CapturedEmailMessage(to, subject, body, isBodyHtml));
        return Task.CompletedTask;
    }
}
