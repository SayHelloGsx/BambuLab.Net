using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Entities;

namespace Gsx.MiHome.Integration
{
    public class MiHomeVoiceBroadcastResultDto
    {
        public int TotalTargets { get; set; }
        public int SucceededCount { get; set; }
        public List<MiHomeVoiceBroadcastFailureDto> Failures { get; set; } = new();
    }
}
