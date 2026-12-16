using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Microsoft.Extensions.Localization;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Notifications;

public sealed record NotificationProviderParameterDescriptor(
    string Key,
    string DisplayNameLocalizationKey,
    string? PlaceholderLocalizationKey = null,
    bool IsRequired = false,
    bool IsSecret = false);
