using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class PrinterFilamentTrayDto
{
    public int Id { get; set; }
    public string TrayInfoIdx { get; set; } = string.Empty;
    public string TrayType { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ColorHex { get; set; } = string.Empty;
    public int NozzleTempMin { get; set; }
    public int NozzleTempMax { get; set; }
    public int? RemainPercent { get; set; }
    public bool IsEmpty { get; set; }
}
