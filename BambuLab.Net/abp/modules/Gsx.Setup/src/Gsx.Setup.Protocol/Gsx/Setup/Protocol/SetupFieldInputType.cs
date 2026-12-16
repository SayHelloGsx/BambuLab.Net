using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SetupFieldInputType
{
    Text = 0,
    Password = 1,
    Number = 2,
    Boolean = 3,
    Select = 4,
    MultiSelect = 5,
    Textarea = 6
}
