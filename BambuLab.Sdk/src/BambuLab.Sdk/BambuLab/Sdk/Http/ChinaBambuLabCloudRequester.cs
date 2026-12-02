using System.Net.Http;

namespace BambuLab.Sdk.Http;

public class ChinaBambuLabCloudRequester : BambuLabCloudRequester
{
    protected override string Domain => BambuLabUrls.ChinaApiDomain;

    public ChinaBambuLabCloudRequester(HttpClient? httpClient = null)
        : base(httpClient)
    {
    }
}
