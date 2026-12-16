using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class SetFanSpeedInput
{
    /// <summary>
    /// 1 = PartCooling, 2 = Auxiliary, 3 = Chamber.
    /// </summary>
    [Range(1, 3)]
    public int FanType { get; set; } = 1;

    [Range(0, 100)]
    public int Percent { get; set; }
}
