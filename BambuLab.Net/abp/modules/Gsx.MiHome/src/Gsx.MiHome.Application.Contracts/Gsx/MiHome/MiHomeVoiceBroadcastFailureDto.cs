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
    public class MiHomeVoiceBroadcastFailureDto
    {
        public Guid SpeakerId { get; set; }
        public string SpeakerName { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
    }
}
