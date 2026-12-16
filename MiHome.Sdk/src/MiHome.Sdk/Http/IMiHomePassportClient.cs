using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiHome.Sdk.Crypto;

namespace MiHome.Sdk.Http;

public interface IMiHomePassportClient
{
    Task<MiHomeQrLoginTicket> StartQrLoginAsync(CancellationToken cancellationToken = default);

    Task<MiHomeQrPollResult> PollQrLoginAsync(
        MiHomeQrLoginTicket ticket,
        TimeSpan? pollWaitTimeout = null,
        CancellationToken cancellationToken = default);

    Task<MiHomeSession> RefreshSessionAsync(
        string xiaomiUserId,
        string passToken,
        string? deviceId = null,
        CancellationToken cancellationToken = default);
}
