using BambuLab.Sdk.Http;

namespace BambuLab.Sdk;

public class ChinaCloudPrinter : Printer
{
    public ChinaCloudPrinter(
        string accessToken,
        string serial,
        string mqttUserName,
        string? lanIpAddress = null,
        string? lanAccessCode = null,
        PrinterModel? model = null)
        : base(BambuPrinterOptions.ForCloud(BambuCloudRegion.China, mqttUserName, accessToken, serial, lanIpAddress, lanAccessCode, model))
    {
    }
}
