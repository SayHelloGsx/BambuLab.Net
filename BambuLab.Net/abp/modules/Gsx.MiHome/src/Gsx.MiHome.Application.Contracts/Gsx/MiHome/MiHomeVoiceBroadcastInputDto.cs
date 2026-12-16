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
    public class MiHomeVoiceBroadcastInputDto
    {
        public Guid? TenantId { get; set; }
        public Guid OwnerId { get; set; }
        public List<Guid> SpeakerIds { get; set; } = new();

        [Required]
        [StringLength(MiHomeSpeakerConsts.MaxSpeechTextLength)]
        public string Text { get; set; } = string.Empty;

        public bool ThrowOnAnyFailure { get; set; }
    }
}
