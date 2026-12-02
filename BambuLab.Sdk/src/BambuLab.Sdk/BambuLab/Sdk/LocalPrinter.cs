namespace BambuLab.Sdk;

public class LocalPrinter : Printer
{
    public LocalPrinter(string ipAddress, string accessCode, string serial, PrinterModel? model = null)
        : base(BambuPrinterOptions.ForLan(ipAddress, accessCode, serial, model))
    {
    }
}
