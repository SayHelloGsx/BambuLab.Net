using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class MoveAxisInput
{
    /// <summary>
    /// "X", "Y", or "Z".
    /// </summary>
    [Required]
    public string Axis { get; set; } = "Z";

    [Range(-250, 250)]
    public float DeltaMillimeters { get; set; }

    [Range(100, 12000)]
    public int FeedrateMmPerMin { get; set; } = 3000;
}
