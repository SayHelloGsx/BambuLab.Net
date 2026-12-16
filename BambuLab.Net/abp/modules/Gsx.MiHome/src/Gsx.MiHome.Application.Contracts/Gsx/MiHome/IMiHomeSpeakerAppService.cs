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
    public interface IMiHomeSpeakerAppService : IApplicationService
    {
        Task<SyncMiHomeSpeakersResultDto> SyncFromCloudAsync(SyncMiHomeSpeakersInputDto input);
        Task<MiHomeSpeakerDto> GetAsync(Guid id);
        Task<PagedResultDto<MiHomeSpeakerDto>> GetListAsync(MiHomeSpeakerGetListInput input);
        Task<MiHomeSpeakerDto> UpdateAsync(Guid id, UpdateMiHomeSpeakerDto input);
        Task SpeakAsync(Guid id, SpeakMiHomeTextInputDto input);
        Task DeleteAsync(Guid id);
    }
}
