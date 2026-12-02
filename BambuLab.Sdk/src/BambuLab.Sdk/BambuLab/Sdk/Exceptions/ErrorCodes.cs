namespace BambuLab.Sdk.Exceptions;

public static class ErrorCodes
{
    public static class MQTTClient
    {
        public const string ClientIsNotConnected = "BambuLab:MQTTClient:0002";
        public const string CommandRejectedByAuthorizationControl = "BambuLab:MQTTClient:0003";
        public const string PublishFailed = "BambuLab:MQTTClient:0004";
    }

    public static class Http
    {
        public const string HttpRequestFailed = "BambuLab:Http:0001";
        public const string LoginFailed = "BambuLab:Http:0002";
        public const string ApiRequestFailed = "BambuLab:Http:0003";
        public const string VerificationCodeRequired = "BambuLab:Http:0004";
        public const string TwoFactorRequired = "BambuLab:Http:0005";
        public const string InvalidAccessToken = "BambuLab:Http:0006";
    }

    public static class Ftp
    {
        public const string LanConfigurationRequired = "BambuLab:Ftp:0001";
        public const string OperationFailed = "BambuLab:Ftp:0002";
    }

    public static class Camera
    {
        public const string LanConfigurationRequired = "BambuLab:Camera:0001";
        public const string UnsupportedStreamType = "BambuLab:Camera:0002";
        public const string StreamAuthenticationFailed = "BambuLab:Camera:0003";
        public const string InvalidFrameReceived = "BambuLab:Camera:0004";
    }
}
