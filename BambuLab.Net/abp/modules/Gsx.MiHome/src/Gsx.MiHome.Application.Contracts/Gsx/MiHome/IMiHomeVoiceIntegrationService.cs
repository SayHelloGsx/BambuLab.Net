using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Entities;

namespace Gsx.MiHome.Integration
{
    [IntegrationService]
    public interface IMiHomeVoiceIntegrationService : IApplicationService
    {
        Task<List<MiHomeVoiceTargetDto>> GetAvailableTargetsForOwnerAsync(
            Guid? tenantId,
            Guid ownerId,
            CancellationToken cancellationToken = default);

        Task<MiHomeVoiceBroadcastResultDto> SpeakToTargetsAsync(
            MiHomeVoiceBroadcastInputDto input,
            CancellationToken cancellationToken = default);
    }
}
