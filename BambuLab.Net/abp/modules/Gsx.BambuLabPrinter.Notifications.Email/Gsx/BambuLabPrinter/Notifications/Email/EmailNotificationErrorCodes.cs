namespace Gsx.BambuLabPrinter.Notifications.Email;

public static class EmailNotificationErrorCodes
{
    private const string Prefix = "BambuLabPrinterEmail";

    public const string RecipientRequired = $"{Prefix}:0001";
    public const string InvalidRecipientEmail = $"{Prefix}:0002";
}
