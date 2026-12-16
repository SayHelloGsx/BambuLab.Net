using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Localization.Devices;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace Gsx.BambuLabPrinter.Devices;

public interface IDeviceAppService : IApplicationService
{
    Task<DeviceDto> GetAsync(Guid id);
    Task<PagedResultDto<DeviceDto>> GetListAsync(DeviceGetListInput input);
    Task<List<DeviceFromCloudDto>> GetCloudDevicesAsync(Guid accountId);
    Task<List<DeviceDto>> ImportFromCloudAsync(ImportCloudDevicesDto input);
    Task<DeviceDto> CreateLanDeviceAsync(CreateLanDeviceDto input);
    Task<DeviceDto> UpdateAsync(Guid id, UpdateDeviceDto input);
    Task<DeviceDto> ConfigureConnectionAsync(Guid id, ConfigureDeviceConnectionDto input);
    Task<DeviceDto> SyncFromCloudAsync(Guid id, ConcurrencyStampInputDto input);
    Task<DeviceNotificationSettingsDto> GetNotificationSettingsAsync(Guid id);
    Task<DeviceNotificationSettingsDto> UpdateNotificationSettingsAsync(Guid id, UpdateDeviceNotificationSettingsDto input);
    Task SendTestNotificationAsync(Guid id, SendTestDeviceNotificationDto input);
    Task DeleteAsync(Guid id);
}
