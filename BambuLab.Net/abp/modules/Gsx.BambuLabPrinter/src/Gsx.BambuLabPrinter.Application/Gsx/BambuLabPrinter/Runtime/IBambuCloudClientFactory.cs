using System.Net.Http;
using BambuLab.Sdk;
using BambuLab.Sdk.Http;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Runtime;

public interface IBambuCloudClientFactory
{
    BambuLabCloudRequester Create(BambuLabCloudTypeEnum cloudType);
}
