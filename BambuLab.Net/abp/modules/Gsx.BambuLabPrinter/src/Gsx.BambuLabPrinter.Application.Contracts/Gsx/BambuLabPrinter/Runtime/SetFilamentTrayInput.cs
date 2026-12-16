using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class SetFilamentTrayInput
{
    public int AmsId { get; set; } = 255;
    public int TrayId { get; set; } = 254;

    [Required]
    public string FilamentCode { get; set; } = "PLA";

    [Required]
    [StringLength(8, MinimumLength = 6)]
    public string ColorHex { get; set; } = "FFFFFFFF";
}
