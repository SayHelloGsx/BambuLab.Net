using System.Net.Http;
using BambuLab.Sdk;
using BambuLab.Sdk.Http;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Runtime;

public interface IBambuPrinterClientFactory
{
    IPrinter Create(BambuPrinterOptions options);
}
