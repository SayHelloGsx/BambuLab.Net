using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

public sealed class SetupValidationIssueModel
{
    public string? FieldKey { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? Code { get; set; }
}
