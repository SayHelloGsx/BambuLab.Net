using System.Net;
using System.Text.Json.Serialization;

namespace MiHome.Sdk;

public class MiHomeCloudException : Exception
{
    public HttpStatusCode? HttpStatusCode { get; }
    public long? MiHomeCode { get; }
    public bool IsAuthExpired { get; }

    public MiHomeCloudException(
        string message,
        HttpStatusCode? httpStatusCode = null,
        long? miHomeCode = null,
        bool isAuthExpired = false,
        Exception? innerException = null)
        : base(message, innerException)
    {
        HttpStatusCode = httpStatusCode;
        MiHomeCode = miHomeCode;
        IsAuthExpired = isAuthExpired
                        || httpStatusCode == System.Net.HttpStatusCode.Unauthorized
                        || miHomeCode is 401 or -4001001;
    }
}
