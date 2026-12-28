using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace Gsx.BambuLabPrinter.Settings;

public interface IBambuLabPrinterSettingsAppService : IApplicationService
{
    Task<BambuLabPrinterSettingsDto> GetAsync();

    Task UpdateAsync(UpdateBambuLabPrinterSettingsDto input);
}
