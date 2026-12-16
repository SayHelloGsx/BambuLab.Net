using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using MiHome.Sdk.Crypto;

namespace MiHome.Sdk.Http;

public interface IMiHomeCloudClient
{
    Task<IReadOnlyList<MiHomeDeviceInfo>> GetDevicesAsync(
        MiHomeSession session,
        CancellationToken cancellationToken = default);

    Task<MiHomeActionResult> CallActionAsync(
        MiHomeSession session,
        string did,
        int siid,
        int aiid,
        IReadOnlyList<object>? arguments = null,
        CancellationToken cancellationToken = default);

    Task<bool> ValidateSessionAsync(
        MiHomeSession session,
        CancellationToken cancellationToken = default);
}
