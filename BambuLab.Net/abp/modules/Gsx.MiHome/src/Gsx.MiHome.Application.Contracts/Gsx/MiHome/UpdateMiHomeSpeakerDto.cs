using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Entities;

namespace Gsx.MiHome.Speakers
{
    public class UpdateMiHomeSpeakerDto : IHasConcurrencyStamp
    {
        [Required]
        [StringLength(MiHomeSpeakerConsts.MaxNameLength)]
        public string Name { get; set; } = string.Empty;

        [Range(1, 999)]
        public int TtsSiid { get; set; } = MiHomeSpeakerConsts.DefaultTtsSiid;

        [Range(1, 999)]
        public int TtsAiid { get; set; } = MiHomeSpeakerConsts.DefaultTtsAiid;

        public bool IsEnabled { get; set; } = true;

        [Required]
        public string ConcurrencyStamp { get; set; } = string.Empty;
    }
}
