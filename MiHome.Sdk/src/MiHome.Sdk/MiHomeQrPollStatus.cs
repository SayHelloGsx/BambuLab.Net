using System.Net;
using System.Text.Json.Serialization;

namespace MiHome.Sdk;

public enum MiHomeQrPollStatus
{
    Pending = 0,
    Succeeded = 1,
    Expired = 2,
    Failed = 3
}
