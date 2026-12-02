using System;
using Gsx.BambuLabPrinter.Localization.Devices;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace Gsx.BambuLabPrinter.Devices;

public class Device : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; protected set; }
    public virtual Guid OwnerId { get; protected set; }
    public virtual Guid? AccountId { get; protected set; }
    public virtual string Serial { get; protected set; } = string.Empty;
    public virtual string Name { get; protected set; } = string.Empty;
    public virtual string ModelName { get; protected set; } = string.Empty;
    public virtual string ProductName { get; protected set; } = string.Empty;
    public virtual PrinterConnectionMode ConnectionMode { get; protected set; }
    public virtual string? IpAddress { get; protected set; }

    [DisableAuditing]
    public virtual string? EncryptedAccessCode { get; protected set; }

    public virtual bool IsEnabled { get; protected set; } = true;
    public virtual bool AutoConnect { get; protected set; }

    protected Device()
    {
    }

    internal Device(
        Guid id,
        Guid? tenantId,
        Guid ownerId,
        Guid? accountId,
        string serial,
        string name,
        string modelName,
        string productName,
        PrinterConnectionMode connectionMode,
        string? ipAddress,
        string? encryptedAccessCode,
        bool autoConnect = false)
        : base(id)
    {
        TenantId = tenantId;
        OwnerId = ownerId;
        AccountId = accountId;
        Serial = Check.NotNullOrWhiteSpace(serial, nameof(serial), DeviceConsts.MaxSerialLength);
        SetName(name);
        ModelName = Check.NotNullOrWhiteSpace(modelName, nameof(modelName), DeviceConsts.MaxModelNameLength);
        ProductName = Check.NotNullOrWhiteSpace(productName, nameof(productName), DeviceConsts.MaxProductNameLength);
        IsEnabled = true;
        AutoConnect = autoConnect;

        ConfigureConnection(connectionMode, ipAddress, encryptedAccessCode);
    }

    public virtual void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), DeviceConsts.MaxNameLength);
    }

    public virtual void SetEnabled(bool isEnabled)
    {
        IsEnabled = isEnabled;
        if (!isEnabled)
        {
            AutoConnect = false;
        }
    }

    public virtual void SetAutoConnect(bool autoConnect)
    {
        AutoConnect = IsEnabled && autoConnect;
    }

    public virtual void ConfigureConnection(
        PrinterConnectionMode mode,
        string? ipAddress,
        string? encryptedAccessCode)
    {
        if (mode is PrinterConnectionMode.Cloud or PrinterConnectionMode.Hybrid && !AccountId.HasValue)
        {
            throw new BusinessException(BambuLabPrinterErrorCodes.Devices.CloudAccountRequired);
        }

        if (mode is PrinterConnectionMode.Lan or PrinterConnectionMode.Hybrid)
        {
            if (string.IsNullOrWhiteSpace(ipAddress) || string.IsNullOrWhiteSpace(encryptedAccessCode))
            {
                throw new BusinessException(BambuLabPrinterErrorCodes.Devices.LanConfigurationRequired);
            }
        }

        ConnectionMode = mode;
        IpAddress = string.IsNullOrWhiteSpace(ipAddress)
            ? null
            : Check.Length(ipAddress.Trim(), nameof(ipAddress), DeviceConsts.MaxIpAddressLength);

        if (!string.IsNullOrWhiteSpace(encryptedAccessCode))
        {
            EncryptedAccessCode = Check.Length(encryptedAccessCode, nameof(encryptedAccessCode), DeviceConsts.MaxEncryptedAccessCodeLength);
        }
    }

    public virtual void UpdateCloudSyncInfo(
        string name,
        string modelName,
        string productName,
        string? encryptedAccessCode)
    {
        SetName(name);
        if (!string.IsNullOrWhiteSpace(modelName))
        {
            ModelName = Check.Length(modelName, nameof(modelName), DeviceConsts.MaxModelNameLength)!;
        }

        if (!string.IsNullOrWhiteSpace(productName))
        {
            ProductName = Check.Length(productName, nameof(productName), DeviceConsts.MaxProductNameLength)!;
        }

        if (!string.IsNullOrWhiteSpace(encryptedAccessCode))
        {
            EncryptedAccessCode = Check.Length(encryptedAccessCode, nameof(encryptedAccessCode), DeviceConsts.MaxEncryptedAccessCodeLength);
        }
    }
}
