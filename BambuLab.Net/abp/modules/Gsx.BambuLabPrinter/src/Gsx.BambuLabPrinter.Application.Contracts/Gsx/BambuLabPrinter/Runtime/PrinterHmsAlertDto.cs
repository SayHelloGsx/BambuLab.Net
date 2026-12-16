using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace Gsx.BambuLabPrinter.Runtime;

public class PrinterHmsAlertDto
{
    public string Code { get; set; } = string.Empty;
    public int Module { get; set; }
    public int Severity { get; set; }
}
