using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace Gsx.BambuLabPrinter.Accounts;

[Area(BambuLabPrinterRemoteServiceConsts.ModuleName)]
[RemoteService(Name = BambuLabPrinterRemoteServiceConsts.RemoteServiceName)]
[Route("api/bambulab-printer/accounts")]
public class BambuLabAccountController : BambuLabPrinterController, IBambuLabAccountAppService
{
    private readonly IBambuLabAccountAppService _accountAppService;

    public BambuLabAccountController(IBambuLabAccountAppService accountAppService)
    {
        _accountAppService = accountAppService;
    }

    [HttpPost("send-email-code")]
    public Task SendEmailCodeAsync([FromBody] SendBambuEmailCodeDto input)
        => _accountAppService.SendEmailCodeAsync(input);

    [HttpPost]
    public Task<BindBambuLabAccountResultDto> BindAsync([FromBody] CreateBambuLabAccountDto input)
        => _accountAppService.BindAsync(input);

    [HttpPut("{id:guid}/credentials")]
    public Task<BindBambuLabAccountResultDto> UpdateCredentialsAsync(Guid id, [FromBody] UpdateBambuLabAccountDto input)
        => _accountAppService.UpdateCredentialsAsync(id, input);

    [HttpPut("{id:guid}/sync")]
    public Task<BambuLabAccountDto> SyncSessionAsync(Guid id, [FromBody] ConcurrencyStampInputDto input)
        => _accountAppService.SyncSessionAsync(id, input);

    [HttpGet("{id:guid}")]
    public Task<BambuLabAccountDto> GetAsync(Guid id)
        => _accountAppService.GetAsync(id);

    [HttpGet]
    public Task<PagedResultDto<BambuLabAccountDto>> GetListAsync([FromQuery] BambuLabAccountGetListInput input)
        => _accountAppService.GetListAsync(input);

    [HttpDelete("{id:guid}")]
    public Task DeleteAsync(Guid id)
        => _accountAppService.DeleteAsync(id);
}
