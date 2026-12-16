using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Gsx.Setup.Protocol;

public sealed class SetupSchemaSnapshotModel
{
    public SetupRuntimeStatusModel Status { get; set; } = new();

    public List<SetupStepDescriptorModel> Steps { get; set; } = new();
}
