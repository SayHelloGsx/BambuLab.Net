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
    public class StartMiHomeQrLoginOutputDto
    {
        public string TicketId { get; set; } = string.Empty;
        public string QrImageUrl { get; set; } = string.Empty;
        public string LoginUrl { get; set; } = string.Empty;
        public int TimeoutSeconds { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
    }
}
