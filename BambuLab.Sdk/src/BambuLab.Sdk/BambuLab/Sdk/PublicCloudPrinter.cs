using BambuLab.Sdk.Http;

namespace BambuLab.Sdk;

public class PublicCloudPrinter : Printer
{
    public PublicCloudPrinter(
        string accessToken,
        string serial,
        string mqttUserName,
        string? lanIpAddress = null,
        string? lanAccessCode = null,
        PrinterModel? model = null)
        : base(BambuPrinterOptions.ForCloud(BambuCloudRegion.Global, mqttUserName, accessToken, serial, lanIpAddress, lanAccessCode, model))
    {
    }
}
