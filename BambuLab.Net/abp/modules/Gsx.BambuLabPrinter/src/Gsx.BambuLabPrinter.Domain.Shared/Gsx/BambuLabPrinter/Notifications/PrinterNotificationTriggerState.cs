namespace Gsx.BambuLabPrinter.Notifications;

public enum PrinterNotificationTriggerState
{
    Prepare = 1,
    Running = 2,
    Pause = 3,
    Finish = 4,
    Failed = 5,
    Idle = 6,
    PrintProgress = 7,
    Online = 10,
    Offline = 11,
    HmsFault = 12
}
