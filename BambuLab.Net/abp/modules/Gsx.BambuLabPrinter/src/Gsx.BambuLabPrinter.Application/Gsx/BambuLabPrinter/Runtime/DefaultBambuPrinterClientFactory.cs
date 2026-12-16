using System.Net.Http;
using BambuLab.Sdk;
using BambuLab.Sdk.Http;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Runtime;

public class DefaultBambuPrinterClientFactory : IBambuPrinterClientFactory, ITransientDependency
{
    public IPrinter Create(BambuPrinterOptions options)
    {
        return new BambuPrinterClient(options);
    }
}
