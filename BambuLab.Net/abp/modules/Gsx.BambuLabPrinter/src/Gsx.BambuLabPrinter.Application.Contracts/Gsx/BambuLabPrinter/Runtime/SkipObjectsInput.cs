using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class SkipObjectsInput
{
    [Required]
    [MinLength(1)]
    public List<int> ObjectIds { get; set; } = new();
}
