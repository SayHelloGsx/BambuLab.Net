using System.Net;
using System.Text.Json.Serialization;

namespace MiHome.Sdk;

public sealed record MiotSpecTtsAction(
    string Model,
    string UrnType,
    int ServiceIid,
    int ActionIid,
    string? ServiceDescription = null,
    string? ActionDescription = null);
