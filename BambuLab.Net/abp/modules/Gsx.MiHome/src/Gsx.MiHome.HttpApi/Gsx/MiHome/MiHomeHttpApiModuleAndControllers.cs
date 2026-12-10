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

[DependsOn(
    typeof(MiHomeApplicationContractsModule),
    typeof(AbpAspNetCoreMvcModule)
)]
public class MiHomeHttpApiModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        PreConfigure<IMvcBuilder>(mvcBuilder =>
        {
            mvcBuilder.AddApplicationPartIfNotExists(typeof(MiHomeHttpApiModule).Assembly);
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpLocalizationOptions>(options =>
        {
            options.Resources
                .Get<MiHomeResource>()
                .AddBaseTypes(typeof(AbpUiResource));
        });
    }
}

public abstract class MiHomeController : AbpControllerBase
{
    protected MiHomeController()
    {
        LocalizationResource = typeof(MiHomeResource);
    }
}

[Area(MiHomeRemoteServiceConsts.ModuleName)]
[RemoteService(Name = MiHomeRemoteServiceConsts.RemoteServiceName)]
[Route("api/mihome/accounts")]
public class MiHomeAccountController : MiHomeController, IMiHomeAccountAppService
{
    private readonly IMiHomeAccountAppService _accountAppService;

    public MiHomeAccountController(IMiHomeAccountAppService accountAppService)
    {
        _accountAppService = accountAppService;
    }

    [HttpPost("qr-login/start")]
    public Task<StartMiHomeQrLoginOutputDto> StartQrLoginAsync() =>
        _accountAppService.StartQrLoginAsync();

    [HttpPost("qr-login/poll")]
    public Task<PollMiHomeQrLoginResultDto> PollQrLoginAsync([FromBody] PollMiHomeQrLoginInputDto input) =>
        _accountAppService.PollQrLoginAsync(input);

    [HttpPost("token")]
    public Task<MiHomeAccountDto> BindByTokenAsync([FromBody] BindMiHomeAccountByTokenDto input) =>
        _accountAppService.BindByTokenAsync(input);

    [HttpPut("{id:guid}/token")]
    public Task<MiHomeAccountDto> UpdateTokenAsync(Guid id, [FromBody] UpdateMiHomeAccountTokenDto input) =>
        _accountAppService.UpdateTokenAsync(id, input);

    [HttpGet("{id:guid}")]
    public Task<MiHomeAccountDto> GetAsync(Guid id) =>
        _accountAppService.GetAsync(id);

    [HttpGet]
    public Task<PagedResultDto<MiHomeAccountDto>> GetListAsync([FromQuery] MiHomeAccountGetListInput input) =>
        _accountAppService.GetListAsync(input);

    [HttpDelete("{id:guid}")]
    public Task DeleteAsync(Guid id) =>
        _accountAppService.DeleteAsync(id);
}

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
