using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace BambuLab.Sdk.Packaging;

public sealed record ThreeMfFilamentRequirement(
    int Id,
    string Type,
    string ColorHex,
    float UsedGrams,
    float UsedMeters);
