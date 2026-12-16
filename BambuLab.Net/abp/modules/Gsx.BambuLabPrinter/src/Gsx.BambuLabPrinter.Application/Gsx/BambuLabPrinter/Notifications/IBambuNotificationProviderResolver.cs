using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Gsx.BambuLabPrinter.Localization;
using Microsoft.Extensions.Localization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Notifications;

public interface IBambuNotificationProviderResolver
{
    IReadOnlyList<IBambuNotificationProvider> GetAll();
    IBambuNotificationProvider? Find(string providerName);
    IBambuNotificationProvider GetRequired(string providerName);
}
