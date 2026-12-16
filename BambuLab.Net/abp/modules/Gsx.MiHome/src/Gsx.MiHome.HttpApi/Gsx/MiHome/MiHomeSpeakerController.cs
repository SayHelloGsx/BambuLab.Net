using System;
using System.Threading.Tasks;
using Gsx.MiHome.Accounts;
using Gsx.MiHome.Localization;
using Gsx.MiHome.Speakers;
using Localization.Resources.AbpUi;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.Mvc.Localization;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;

namespace Gsx.MiHome;

[Area(MiHomeRemoteServiceConsts.ModuleName)]
[RemoteService(Name = MiHomeRemoteServiceConsts.RemoteServiceName)]
[Route("api/mihome/speakers")]
public class MiHomeSpeakerController : MiHomeController, IMiHomeSpeakerAppService
{
    private readonly IMiHomeSpeakerAppService _speakerAppService;

    public MiHomeSpeakerController(IMiHomeSpeakerAppService speakerAppService)
    {
        _speakerAppService = speakerAppService;
    }

    [HttpPost("sync")]
    public Task<SyncMiHomeSpeakersResultDto> SyncFromCloudAsync([FromBody] SyncMiHomeSpeakersInputDto input) =>
        _speakerAppService.SyncFromCloudAsync(input);

    [HttpGet("{id:guid}")]
    public Task<MiHomeSpeakerDto> GetAsync(Guid id) =>
        _speakerAppService.GetAsync(id);

    [HttpGet]
    public Task<PagedResultDto<MiHomeSpeakerDto>> GetListAsync([FromQuery] MiHomeSpeakerGetListInput input) =>
        _speakerAppService.GetListAsync(input);

    [HttpPut("{id:guid}")]
    public Task<MiHomeSpeakerDto> UpdateAsync(Guid id, [FromBody] UpdateMiHomeSpeakerDto input) =>
        _speakerAppService.UpdateAsync(id, input);

    [HttpPost("{id:guid}/speak")]
    public Task SpeakAsync(Guid id, [FromBody] SpeakMiHomeTextInputDto input) =>
        _speakerAppService.SpeakAsync(id, input);

    [HttpDelete("{id:guid}")]
    public Task DeleteAsync(Guid id) =>
        _speakerAppService.DeleteAsync(id);
}
