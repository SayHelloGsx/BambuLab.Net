using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Localization.Accounts;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Accounts;

public interface IBambuLabAccountAppService : IApplicationService
{
    Task SendEmailCodeAsync(SendBambuEmailCodeDto input);
    Task<BindBambuLabAccountResultDto> BindAsync(CreateBambuLabAccountDto input);
    Task<BindBambuLabAccountResultDto> UpdateCredentialsAsync(Guid id, UpdateBambuLabAccountDto input);
    Task<BambuLabAccountDto> SyncSessionAsync(Guid id, ConcurrencyStampInputDto input);
    Task<BambuLabAccountDto> GetAsync(Guid id);
    Task<PagedResultDto<BambuLabAccountDto>> GetListAsync(BambuLabAccountGetListInput input);
    Task DeleteAsync(Guid id);
}
