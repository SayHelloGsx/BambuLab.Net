using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Microsoft.Extensions.Localization;
using Volo.Abp;

namespace Gsx.Setup.Contributors;

public sealed class SetupDescribeContext
{
    public SetupDescribeContext(
        SetupExecutionChannel channel,
        bool isInitialized,
        IStringLocalizer defaultLocalizer,
        IServiceProvider serviceProvider)
    {
        Channel = channel;
        IsInitialized = isInitialized;
        DefaultLocalizer = defaultLocalizer;
        ServiceProvider = serviceProvider;
    }

    public SetupExecutionChannel Channel { get; }

    public bool IsInitialized { get; }

    public IStringLocalizer DefaultLocalizer { get; }

    public IServiceProvider ServiceProvider { get; }
}
