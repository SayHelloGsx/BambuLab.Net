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
    public class PollMiHomeQrLoginInputDto
    {
        [Required]
        [StringLength(128)]
        public string TicketId { get; set; } = string.Empty;

        [StringLength(MiHomeAccountConsts.MaxDisplayNameLength)]
        public string? DisplayName { get; set; }

        /// <summary>
        /// Optional existing account ID when re-authenticating an already-bound MiHome account.
        /// </summary>
        public Guid? TargetAccountId { get; set; }

        public string? ConcurrencyStamp { get; set; }
    }
}
