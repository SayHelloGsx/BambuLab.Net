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
    public interface IMiHomeAccountAppService : IApplicationService
    {
        Task<StartMiHomeQrLoginOutputDto> StartQrLoginAsync();
        Task<PollMiHomeQrLoginResultDto> PollQrLoginAsync(PollMiHomeQrLoginInputDto input);
        Task<MiHomeAccountDto> BindByTokenAsync(BindMiHomeAccountByTokenDto input);
        Task<MiHomeAccountDto> UpdateTokenAsync(Guid id, UpdateMiHomeAccountTokenDto input);
        Task<MiHomeAccountDto> GetAsync(Guid id);
        Task<PagedResultDto<MiHomeAccountDto>> GetListAsync(MiHomeAccountGetListInput input);
        Task DeleteAsync(Guid id);
    }
}
