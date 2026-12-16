using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Models;

public sealed record HmsErrorEntry(int Attribute, int Code, string FormattedCode, int Module, int Severity);
