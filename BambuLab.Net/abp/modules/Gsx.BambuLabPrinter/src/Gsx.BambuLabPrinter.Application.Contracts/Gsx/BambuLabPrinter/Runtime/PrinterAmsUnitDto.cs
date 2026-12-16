using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class PrinterAmsUnitDto
{
    public int Id { get; set; }
    public string HumidityLevel { get; set; } = string.Empty;
    public int? HumidityRawPercent { get; set; }
    public float Temperature { get; set; }
    public int RemainingDryingMinutes { get; set; }
    public List<PrinterFilamentTrayDto> Trays { get; set; } = new();
}
