namespace Gsx.BambuLabPrinter.Notifications;

public enum PrinterNotificationTriggerState
{
    Prepare = 1,
    Running = 2,
    Pause = 3,
    Finish = 4,
    Failed = 5,
    Idle = 6,
    Online = 10,
    Offline = 11,
    HmsFault = 12
}

public static class DeviceNotificationConsts
{
    public const string ConsoleProviderName = "Console";
    public const int MaxProviderNameLength = 64;
    public const int MaxCustomTemplateLength = 2000;
    public const int MaxParametersJsonLength = 4096;
}
