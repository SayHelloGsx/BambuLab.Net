namespace Gsx.BambuLabPrinter;

public enum BambuLabCloudTypeEnum
{
    Public = 0,
    China = 1
}

public enum BambuAccountLoginMethod
{
    Password = 0,
    EmailCode = 1,
    AccessToken = 2
}

public enum PrinterConnectionMode
{
    Cloud = 0,
    Lan = 1,
    Hybrid = 2
}

public enum BambuSessionState
{
    Disconnected = 0,
    Connecting = 1,
    Connected = 2,
    Faulted = 3
}
