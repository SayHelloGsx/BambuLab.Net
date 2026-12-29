using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class SetTemperatureInput
{
    /// <summary>
    /// Target zone: "Bed", "Nozzle", "RightNozzle", "LeftNozzle", or "Chamber".
    /// </summary>
    [Required]
    public string Target { get; set; } = "Bed";

    [Range(0, 350)]
    public int Temperature { get; set; }
}
