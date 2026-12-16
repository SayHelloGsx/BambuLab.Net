using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BambuLab.Sdk.Http;

public enum BambuCloudLoginStatus
{
    Succeeded = 0,
    VerificationCodeRequired = 1,
    TwoFactorRequired = 2,
    Failed = 3
}
