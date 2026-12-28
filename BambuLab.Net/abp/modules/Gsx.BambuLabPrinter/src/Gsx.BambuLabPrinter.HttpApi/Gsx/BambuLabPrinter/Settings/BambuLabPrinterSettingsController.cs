using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace Gsx.BambuLabPrinter.Settings;

[Area(BambuLabPrinterRemoteServiceConsts.ModuleName)]
[RemoteService(Name = BambuLabPrinterRemoteServiceConsts.RemoteServiceName)]
[Route("api/bambulab-printer/settings")]
public class BambuLabPrinterSettingsController : BambuLabPrinterController, IBambuLabPrinterSettingsAppService
{
    private readonly IBambuLabPrinterSettingsAppService _settingsAppService;

    public BambuLabPrinterSettingsController(IBambuLabPrinterSettingsAppService settingsAppService)
    {
        _settingsAppService = settingsAppService;
    }

    [HttpGet]
    public Task<BambuLabPrinterSettingsDto> GetAsync()
        => _settingsAppService.GetAsync();

    [HttpPut]
    public Task UpdateAsync([FromBody] UpdateBambuLabPrinterSettingsDto input)
        => _settingsAppService.UpdateAsync(input);
}
