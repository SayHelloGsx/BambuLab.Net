using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class SendGcodeInput
{
    [Required]
    [StringLength(2048)]
    public string Gcode { get; set; } = string.Empty;
}
