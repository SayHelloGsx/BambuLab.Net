using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Exceptions;

namespace BambuLab.Sdk.Camera;

public sealed record CameraStreamDescriptor(
    CameraStreamType StreamType,
    bool IsAvailable,
    string? RtspsUrl = null,
    int? Port = null);
