using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class SetPrintSpeedInput
{
    [Range(1, 4)]
    public int SpeedLevel { get; set; } = 2;
}
