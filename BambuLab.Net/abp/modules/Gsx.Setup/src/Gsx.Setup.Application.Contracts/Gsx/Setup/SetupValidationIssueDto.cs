using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Gsx.Setup;

public class SetupValidationIssueDto
{
    public string? FieldKey { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? Code { get; set; }
}
