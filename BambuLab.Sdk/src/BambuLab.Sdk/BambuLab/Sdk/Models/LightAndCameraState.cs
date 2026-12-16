using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

public sealed record LightAndCameraState(
    LightStateEnum ChamberLight,
    LightStateEnum WorkLight,
    bool IsRecording,
    bool IsTimelapseEnabled,
    string? RtspUrl);
