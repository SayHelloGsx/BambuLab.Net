using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class ThreeMfPlateSummaryDto
{
    public int PlateNumber { get; set; }
    public string Name { get; set; } = string.Empty;
    public int EstimatedTimeSeconds { get; set; }
    public float TotalWeightGrams { get; set; }
    public bool HasGcode { get; set; }
    public string? ThumbnailBase64Png { get; set; }
}
