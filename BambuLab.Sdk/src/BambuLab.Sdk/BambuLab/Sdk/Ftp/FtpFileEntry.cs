using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Exceptions;
using FluentFTP;

namespace BambuLab.Sdk.Ftp;

public sealed record FtpFileEntry(
    string Name,
    string FullPath,
    long SizeBytes,
    bool IsDirectory,
    DateTime ModifiedTimeUtc);
