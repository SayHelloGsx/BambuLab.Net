using Volo.Abp.Localization;

namespace Gsx.MiHome.Localization
{
    [LocalizationResourceName("MiHome")]
    public class MiHomeResource
    {
    }
}

namespace Gsx.MiHome
{
    public enum MiHomeAccountLoginMethod
    {
        QrCode = 1,
        ManualToken = 2
    }

    public static class MiHomeAccountConsts
    {
        public const int MaxXiaomiUserIdLength = 64;
        public const int MaxCUserIdLength = 128;
        public const int MaxDisplayNameLength = 128;
        public const int MaxDeviceIdLength = 64;
        public const int MaxEncryptedSecretLength = 4096;
    }

    public static class MiHomeSpeakerConsts
    {
        public const int MaxDidLength = 64;
        public const int MaxNameLength = 128;
        public const int MaxModelLength = 128;
        public const int MaxSpeechTextLength = 1000;
        public const int DefaultTtsSiid = 5;
        public const int DefaultTtsAiid = 1;
    }

    public static class MiHomeErrorCodes
    {
        public static class Accounts
        {
            public const string AlreadyExists = "MiHome:Accounts:AlreadyExists";
            public const string QrTicketExpired = "MiHome:Accounts:QrTicketExpired";
            public const string LoginFailed = "MiHome:Accounts:LoginFailed";
            public const string SessionExpired = "MiHome:Accounts:SessionExpired";
            public const string AccessDenied = "MiHome:Accounts:AccessDenied";
        }

        public static class Speakers
        {
            public const string AlreadyExists = "MiHome:Speakers:AlreadyExists";
            public const string NotSelected = "MiHome:Speakers:NotSelected";
            public const string NotAvailable = "MiHome:Speakers:NotAvailable";
            public const string SpeakFailed = "MiHome:Speakers:SpeakFailed";
            public const string AccessDenied = "MiHome:Speakers:AccessDenied";
        }
    }
}
