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
    public class BindMiHomeAccountByTokenDto
    {
        [Required]
        [StringLength(MiHomeAccountConsts.MaxXiaomiUserIdLength)]
        public string XiaomiUserId { get; set; } = string.Empty;

        [Required]
        [StringLength(2048)]
        public string ServiceToken { get; set; } = string.Empty;

        [Required]
        [StringLength(512)]
        public string Ssecurity { get; set; } = string.Empty;

        [StringLength(2048)]
        public string? PassToken { get; set; }

        [StringLength(MiHomeAccountConsts.MaxDisplayNameLength)]
        public string? DisplayName { get; set; }
    }
}
