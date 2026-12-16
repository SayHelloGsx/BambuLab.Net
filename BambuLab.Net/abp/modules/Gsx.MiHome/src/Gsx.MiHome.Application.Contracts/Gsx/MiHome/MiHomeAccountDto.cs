using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Entities;

namespace Gsx.MiHome.Accounts
{
    public class MiHomeAccountDto : ExtensibleFullAuditedEntityDto<Guid>, IHasConcurrencyStamp
    {
        public Guid OwnerId { get; set; }
        public string XiaomiUserId { get; set; } = string.Empty;
        public string? CUserId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public MiHomeAccountLoginMethod LoginMethod { get; set; }
        public DateTime? TokenExpiresAtUtc { get; set; }
        public bool HasValidSession { get; set; }
        public string ConcurrencyStamp { get; set; } = string.Empty;
    }
}
