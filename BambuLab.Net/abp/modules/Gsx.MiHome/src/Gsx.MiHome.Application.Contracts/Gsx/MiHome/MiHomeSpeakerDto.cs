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
    public class MiHomeSpeakerDto : ExtensibleFullAuditedEntityDto<Guid>, IHasConcurrencyStamp
    {
        public Guid OwnerId { get; set; }
        public Guid AccountId { get; set; }
        public string? AccountDisplayName { get; set; }
        public string Did { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public int TtsSiid { get; set; }
        public int TtsAiid { get; set; }
        public bool IsOnline { get; set; }
        public bool IsEnabled { get; set; }
        public string ConcurrencyStamp { get; set; } = string.Empty;
    }
}
