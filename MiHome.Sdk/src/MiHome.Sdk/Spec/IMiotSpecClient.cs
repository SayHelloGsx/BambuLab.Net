using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiHome.Sdk.Spec;

public interface IMiotSpecClient
{
    Task<MiotSpecTtsAction?> ResolveXiaoAiTtsActionAsync(
        string model,
        CancellationToken cancellationToken = default);

    bool IsLikelySpeakerCandidate(string? model, string? deviceName = null);
}
