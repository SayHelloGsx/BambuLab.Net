using System.Net.Http;

namespace BambuLab.Sdk.Http;

public class PublicBambuLabCloudRequester : BambuLabCloudRequester
{
    protected override string Domain => BambuLabUrls.WorldwideApiDomain;

    public PublicBambuLabCloudRequester(HttpClient? httpClient = null)
        : base(httpClient)
    {
    }
}
