using System.Net.Http;
using BambuLab.Sdk;
using BambuLab.Sdk.Http;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Runtime;

public interface IBambuCloudClientFactory
{
    BambuLabCloudRequester Create(BambuLabCloudTypeEnum cloudType);
}

public class DefaultBambuCloudClientFactory : IBambuCloudClientFactory, ITransientDependency
{
    private readonly IHttpClientFactory _httpClientFactory;

    public DefaultBambuCloudClientFactory(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public BambuLabCloudRequester Create(BambuLabCloudTypeEnum cloudType)
    {
        var httpClient = _httpClientFactory.CreateClient("BambuLabCloud");
        return cloudType switch
        {
            BambuLabCloudTypeEnum.Public => new PublicBambuLabCloudRequester(httpClient),
            BambuLabCloudTypeEnum.China => new ChinaBambuLabCloudRequester(httpClient),
            _ => throw new Accounts.BambuLabCloudTypeNotSupportException(cloudType)
        };
    }
}

public interface IBambuPrinterClientFactory
{
    IPrinter Create(BambuPrinterOptions options);
}

public class DefaultBambuPrinterClientFactory : IBambuPrinterClientFactory, ITransientDependency
{
    public IPrinter Create(BambuPrinterOptions options)
    {
        return new BambuPrinterClient(options);
    }
}
