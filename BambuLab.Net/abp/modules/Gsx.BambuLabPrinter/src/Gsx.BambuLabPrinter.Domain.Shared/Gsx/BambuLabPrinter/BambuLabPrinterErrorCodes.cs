namespace Gsx.BambuLabPrinter;

public static class BambuLabPrinterErrorCodes
{
    private const string ErrorCodePrefix = "BambuLabPrinter";

    public static class Accounts
    {
        private const string Prefix = $"{ErrorCodePrefix}:Account";
        public const string AccountAlreadyExist = $"{Prefix}:0001";
        public const string CloudTypeNotSupport = $"{Prefix}:0002";
        public const string LoginFailed = $"{Prefix}:0003";
        public const string NotOwner = $"{Prefix}:0004";
        public const string SessionExpired = $"{Prefix}:0007";
    }

    public static class Devices
    {
        private const string Prefix = $"{ErrorCodePrefix}:Device";
        public const string NotFoundFromCloud = $"{Prefix}:0001";
        public const string DeviceAlreadyExist = $"{Prefix}:0002";
        public const string LanConfigurationRequired = $"{Prefix}:0003";
        public const string NotOwner = $"{Prefix}:0004";
        public const string CloudAccountRequired = $"{Prefix}:0005";
        public const string WriteControlRejected = $"{Prefix}:0006";
        public const string UnknownNotificationProvider = $"{Prefix}:0007";
        public const string InvalidNotificationScheduleCron = $"{Prefix}:0008";
        public const string InvalidNotificationTimeZone = $"{Prefix}:0009";
        public const string InvalidNotificationProgressThresholds = $"{Prefix}:0010";
    }
}
