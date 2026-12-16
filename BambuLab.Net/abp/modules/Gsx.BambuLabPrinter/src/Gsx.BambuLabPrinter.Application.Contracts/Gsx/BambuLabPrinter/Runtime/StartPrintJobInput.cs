using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class StartPrintJobInput
{
    [Required]
    public string FileName { get; set; } = string.Empty;

    [Range(1, 64)]
    public int PlateNumber { get; set; } = 1;

    public bool UseAms { get; set; } = true;
    public List<int>? AmsMapping { get; set; }
    public bool BedLeveling { get; set; } = true;
    public bool FlowCalibration { get; set; }
    public bool VibrationCalibration { get; set; }
    public bool Timelapse { get; set; }
}
