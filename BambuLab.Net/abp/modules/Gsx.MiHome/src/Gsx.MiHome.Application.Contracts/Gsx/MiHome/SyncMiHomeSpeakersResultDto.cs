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
    public class SyncMiHomeSpeakersResultDto
    {
        public int TotalCloudDevices { get; set; }
        public int AddedCount { get; set; }
        public int UpdatedCount { get; set; }
        public List<MiHomeSpeakerDto> Speakers { get; set; } = new();
    }
}
