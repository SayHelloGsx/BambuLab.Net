namespace BambuLab.Sdk.Http;

public static class BambuLabUrls
{
    public const string ChinaApiDomain = "https://api.bambulab.cn/";
    public const string WorldwideApiDomain = "https://api.bambulab.com/";

    public const string ChinaMqttHost = "cn.mqtt.bambulab.com";
    public const string WorldwideMqttHost = "us.mqtt.bambulab.com";

    public const string LoginUrl = "v1/user-service/user/login";
    public const string SendEmailCodeUrl = "v1/user-service/user/sendemail/code";
    public const string SendSmsCodeUrl = "v1/user-service/user/sendsmscode";
    public const string TfaLoginUrl = "api/sign-in/tfa";
    public const string RefreshTokenUrl = "v1/user-service/user/refreshtoken";
    public const string UserPreferenceUrl = "v1/design-user-service/my/preference";
    public const string DeviceListUrl = "v1/iot-service/api/user/bind";
    public const string TasksUrl = "v1/user-service/my/task";
    public const string SlicerSettingsUrl = "v1/iot-service/api/slicer/setting";

    public static string GetMqttHost(BambuCloudRegion region) =>
        region == BambuCloudRegion.China ? ChinaMqttHost : WorldwideMqttHost;
}
