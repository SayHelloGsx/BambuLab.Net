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

public class SetupFieldVisibilityConditionDto
{
    public string DependsOnFieldKey { get; set; } = string.Empty;

    public List<string> AllowedValues { get; set; } = new();
}
