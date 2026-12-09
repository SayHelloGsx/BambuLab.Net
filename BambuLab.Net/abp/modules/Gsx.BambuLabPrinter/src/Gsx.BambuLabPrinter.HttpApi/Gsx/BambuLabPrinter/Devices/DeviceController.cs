using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Accounts;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Application.Dtos;

namespace Gsx.BambuLabPrinter.Devices;

[Area(BambuLabPrinterRemoteServiceConsts.ModuleName)]
[RemoteService(Name = BambuLabPrinterRemoteServiceConsts.RemoteServiceName)]
[Route("api/bambulab-printer/devices")]
public class DeviceController : BambuLabPrinterController, IDeviceAppService
{
    private readonly IDeviceAppService _deviceAppService;

    public DeviceController(IDeviceAppService deviceAppService)
    {
        _deviceAppService = deviceAppService;
    }

    [HttpGet("{id:guid}")]
    public Task<DeviceDto> GetAsync(Guid id)
        => _deviceAppService.GetAsync(id);

    [HttpGet]
    public Task<PagedResultDto<DeviceDto>> GetListAsync([FromQuery] DeviceGetListInput input)
        => _deviceAppService.GetListAsync(input);

    [HttpGet("cloud/{accountId:guid}")]
    public Task<List<DeviceFromCloudDto>> GetCloudDevicesAsync(Guid accountId)
        => _deviceAppService.GetCloudDevicesAsync(accountId);

    [HttpPost("import-cloud")]
    public Task<List<DeviceDto>> ImportFromCloudAsync([FromBody] ImportCloudDevicesDto input)
        => _deviceAppService.ImportFromCloudAsync(input);

    [HttpPost("lan")]
    public Task<DeviceDto> CreateLanDeviceAsync([FromBody] CreateLanDeviceDto input)
        => _deviceAppService.CreateLanDeviceAsync(input);

    [HttpPut("{id:guid}")]
    public Task<DeviceDto> UpdateAsync(Guid id, [FromBody] UpdateDeviceDto input)
        => _deviceAppService.UpdateAsync(id, input);

    [HttpPut("{id:guid}/connection")]
    public Task<DeviceDto> ConfigureConnectionAsync(Guid id, [FromBody] ConfigureDeviceConnectionDto input)
        => _deviceAppService.ConfigureConnectionAsync(id, input);

    [HttpPut("{id:guid}/sync-cloud")]
    public Task<DeviceDto> SyncFromCloudAsync(Guid id, [FromBody] ConcurrencyStampInputDto input)
        => _deviceAppService.SyncFromCloudAsync(id, input);

    [HttpGet("{id:guid}/notifications")]
    public Task<DeviceNotificationSettingsDto> GetNotificationSettingsAsync(Guid id)
        => _deviceAppService.GetNotificationSettingsAsync(id);

    [HttpPut("{id:guid}/notifications")]
    public Task<DeviceNotificationSettingsDto> UpdateNotificationSettingsAsync(
        Guid id,
        [FromBody] UpdateDeviceNotificationSettingsDto input)
        => _deviceAppService.UpdateNotificationSettingsAsync(id, input);

    [HttpPost("{id:guid}/notifications/test")]
    public Task SendTestNotificationAsync(
        Guid id,
        [FromBody] SendTestDeviceNotificationDto input)
        => _deviceAppService.SendTestNotificationAsync(id, input);

    [HttpDelete("{id:guid}")]
    public Task DeleteAsync(Guid id)
        => _deviceAppService.DeleteAsync(id);
}
