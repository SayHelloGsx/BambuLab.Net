using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class PrinterCameraInfoDto
{
    public string StreamType { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
    public string? RtspsUrl { get; set; }
    public int? Port { get; set; }
}
