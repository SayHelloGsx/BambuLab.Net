using System;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Accounts;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace Gsx.BambuLabPrinter.Devices;

public class DeviceManager : DomainService
{
    protected virtual IDeviceRepository DeviceRepository { get; }

    public DeviceManager(IDeviceRepository deviceRepository)
    {
        DeviceRepository = deviceRepository;
    }

    public virtual async Task<Device> CreateCloudDeviceAsync(
        BambuLabAccount bambuLabAccount,
        string serial,
        string name,
        string modelName,
        string productName,
        string encryptedAccessCode,
        string? lanIpAddress = null,
        bool autoConnect = false,
        CancellationToken cancellationToken = default)
    {
        Check.NotNull(bambuLabAccount, nameof(bambuLabAccount));
        Check.NotNullOrWhiteSpace(serial, nameof(serial));

        if (await DeviceRepository.ExistsAsync(serial.Trim(), null, cancellationToken))
        {
            throw new DeviceAlreadyExistsException(serial.Trim());
        }

        var mode = string.IsNullOrWhiteSpace(lanIpAddress)
            ? PrinterConnectionMode.Cloud
            : PrinterConnectionMode.Hybrid;

        return new Device(
            GuidGenerator.Create(),
            CurrentTenant.Id,
            bambuLabAccount.OwnerId,
            bambuLabAccount.Id,
            serial.Trim(),
            name,
            string.IsNullOrWhiteSpace(modelName) ? "Unknown" : modelName,
            string.IsNullOrWhiteSpace(productName) ? "Bambu Printer" : productName,
            mode,
            lanIpAddress,
            encryptedAccessCode,
            autoConnect);
    }

    public virtual async Task<Device> CreateLanDeviceAsync(
        Guid ownerId,
        string serial,
        string name,
        string modelName,
        string productName,
        string ipAddress,
        string encryptedAccessCode,
        bool autoConnect = false,
        CancellationToken cancellationToken = default)
    {
        Check.NotNullOrWhiteSpace(serial, nameof(serial));
        Check.NotNullOrWhiteSpace(ipAddress, nameof(ipAddress));
        Check.NotNullOrWhiteSpace(encryptedAccessCode, nameof(encryptedAccessCode));

        if (await DeviceRepository.ExistsAsync(serial.Trim(), null, cancellationToken))
        {
            throw new DeviceAlreadyExistsException(serial.Trim());
        }

        return new Device(
            GuidGenerator.Create(),
            CurrentTenant.Id,
            ownerId,
            null,
            serial.Trim(),
            name,
            string.IsNullOrWhiteSpace(modelName) ? "Unknown" : modelName,
            string.IsNullOrWhiteSpace(productName) ? "Bambu Printer" : productName,
            PrinterConnectionMode.Lan,
            ipAddress.Trim(),
            encryptedAccessCode,
            autoConnect);
    }
}
