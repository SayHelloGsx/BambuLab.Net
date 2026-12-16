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
    public class PollMiHomeQrLoginResultDto
    {
        public MiHomeQrLoginPollStatus Status { get; set; }
        public MiHomeAccountDto? Account { get; set; }
        public string? ErrorMessage { get; set; }
    }
}
