using Volo.Abp;

namespace Gsx.BambuLabPrinter.Devices;

public class DeviceAlreadyExistsException : BusinessException
{
    public virtual string Serial { get; }

    public DeviceAlreadyExistsException(string serial)
        : base(BambuLabPrinterErrorCodes.Devices.DeviceAlreadyExist)
    {
        Serial = serial;
        WithData("Serial", serial);
    }
}
