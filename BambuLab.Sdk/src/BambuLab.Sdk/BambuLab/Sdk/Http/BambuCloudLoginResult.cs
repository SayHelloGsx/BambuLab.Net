using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BambuLab.Sdk.Http;

public sealed record BambuCloudLoginResult(
    BambuCloudLoginStatus Status,
    AccessTokenData? TokenData = null,
    string? TfaKey = null,
    string? ErrorMessage = null)
{
    public bool IsSuccess => Status == BambuCloudLoginStatus.Succeeded && TokenData != null && !string.IsNullOrWhiteSpace(TokenData.AccessToken);
}
