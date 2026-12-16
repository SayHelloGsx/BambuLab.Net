using Volo.Abp.Localization;

namespace Gsx.MiHome
{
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
