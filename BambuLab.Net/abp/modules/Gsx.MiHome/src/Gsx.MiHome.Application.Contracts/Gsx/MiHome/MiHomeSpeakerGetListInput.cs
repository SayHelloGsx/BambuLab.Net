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
    public class MiHomeSpeakerGetListInput : PagedAndSortedResultRequestDto
    {
        public Guid? OwnerId { get; set; }
        public Guid? AccountId { get; set; }
        public bool? IsEnabled { get; set; }
        public string? Filter { get; set; }
    }
}
