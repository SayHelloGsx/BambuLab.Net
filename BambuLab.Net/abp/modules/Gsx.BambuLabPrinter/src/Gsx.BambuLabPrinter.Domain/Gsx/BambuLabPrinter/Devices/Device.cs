using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Gsx.BambuLabPrinter.Localization.Devices;
using Gsx.BambuLabPrinter.Notifications;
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
    public virtual ICollection<DeviceNotificationRule> NotificationRules { get; protected set; }

    protected Device()
    {
        NotificationRules = new Collection<DeviceNotificationRule>();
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
        NotificationRules = new Collection<DeviceNotificationRule>();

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

    public virtual void SetNotificationRules(
        IEnumerable<DeviceNotificationRuleSpec> specs,
        Func<Guid> guidFactory)
    {
        Check.NotNull(specs, nameof(specs));
        Check.NotNull(guidFactory, nameof(guidFactory));

        NotificationRules ??= new Collection<DeviceNotificationRule>();

        var normalizedSpecs = new Dictionary<(PrinterNotificationTriggerState State, string ProviderKey), DeviceNotificationRuleSpec>();
        foreach (var spec in specs)
        {
            var provider = Check.NotNullOrWhiteSpace(
                spec.ProviderName?.Trim(),
                nameof(spec.ProviderName),
                DeviceNotificationConsts.MaxProviderNameLength);
            var key = (spec.TriggerState, provider.ToUpperInvariant());
            normalizedSpecs[key] = spec with { ProviderName = provider };
        }

        var toRemove = NotificationRules
            .Where(existing => !normalizedSpecs.ContainsKey((existing.TriggerState, existing.ProviderName.ToUpperInvariant())))
            .ToList();

        foreach (var obsolete in toRemove)
        {
            NotificationRules.Remove(obsolete);
        }

        foreach (var (key, spec) in normalizedSpecs)
        {
            var existing = NotificationRules.FirstOrDefault(r =>
                r.TriggerState == key.State &&
                string.Equals(r.ProviderName, spec.ProviderName, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                existing.Update(
                    spec.IsEnabled,
                    spec.CustomTemplate,
                    spec.ParametersJson,
                    spec.CultureName,
                    spec.ActiveScheduleCron,
                    spec.TimeZoneId,
                    spec.ProgressThresholds);
            }
            else
            {
                NotificationRules.Add(new DeviceNotificationRule(
                    guidFactory(),
                    Id,
                    spec.TriggerState,
                    spec.ProviderName,
                    spec.IsEnabled,
                    spec.CustomTemplate,
                    spec.ParametersJson,
                    spec.CultureName,
                    spec.ActiveScheduleCron,
                    spec.TimeZoneId,
                    spec.ProgressThresholds));
            }
        }
    }
}
