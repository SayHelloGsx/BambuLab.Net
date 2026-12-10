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
    public class MiHomeAccountDto : ExtensibleFullAuditedEntityDto<Guid>, IHasConcurrencyStamp
    {
        public Guid OwnerId { get; set; }
        public string XiaomiUserId { get; set; } = string.Empty;
        public string? CUserId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public MiHomeAccountLoginMethod LoginMethod { get; set; }
        public DateTime? TokenExpiresAtUtc { get; set; }
        public bool HasValidSession { get; set; }
        public string ConcurrencyStamp { get; set; } = string.Empty;
    }

    public class MiHomeAccountGetListInput : PagedAndSortedResultRequestDto
    {
        public Guid? OwnerId { get; set; }
        public string? Filter { get; set; }
    }

    public class StartMiHomeQrLoginOutputDto
    {
        public string TicketId { get; set; } = string.Empty;
        public string QrImageUrl { get; set; } = string.Empty;
        public string LoginUrl { get; set; } = string.Empty;
        public int TimeoutSeconds { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
    }

    public enum MiHomeQrLoginPollStatus
    {
        Pending = 0,
        Succeeded = 1,
        Expired = 2,
        Failed = 3
    }

    public class PollMiHomeQrLoginInputDto
    {
        [Required]
        [StringLength(128)]
        public string TicketId { get; set; } = string.Empty;

        [StringLength(MiHomeAccountConsts.MaxDisplayNameLength)]
        public string? DisplayName { get; set; }

        /// <summary>
        /// Optional existing account ID when re-authenticating an already-bound MiHome account.
        /// </summary>
        public Guid? TargetAccountId { get; set; }

        public string? ConcurrencyStamp { get; set; }
    }

    public class PollMiHomeQrLoginResultDto
    {
        public MiHomeQrLoginPollStatus Status { get; set; }
        public MiHomeAccountDto? Account { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class BindMiHomeAccountByTokenDto
    {
        [Required]
        [StringLength(MiHomeAccountConsts.MaxXiaomiUserIdLength)]
        public string XiaomiUserId { get; set; } = string.Empty;

        [Required]
        [StringLength(2048)]
        public string ServiceToken { get; set; } = string.Empty;

        [Required]
        [StringLength(512)]
        public string Ssecurity { get; set; } = string.Empty;

        [StringLength(2048)]
        public string? PassToken { get; set; }

        [StringLength(MiHomeAccountConsts.MaxDisplayNameLength)]
        public string? DisplayName { get; set; }
    }

    public class UpdateMiHomeAccountTokenDto : IHasConcurrencyStamp
    {
        [Required]
        [StringLength(2048)]
        public string ServiceToken { get; set; } = string.Empty;

        [Required]
        [StringLength(512)]
        public string Ssecurity { get; set; } = string.Empty;

        [StringLength(2048)]
        public string? PassToken { get; set; }

        [StringLength(MiHomeAccountConsts.MaxDisplayNameLength)]
        public string? DisplayName { get; set; }

        [Required]
        public string ConcurrencyStamp { get; set; } = string.Empty;
    }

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

namespace Gsx.MiHome.Speakers
{
    public class MiHomeSpeakerDto : ExtensibleFullAuditedEntityDto<Guid>, IHasConcurrencyStamp
    {
        public Guid OwnerId { get; set; }
        public Guid AccountId { get; set; }
        public string? AccountDisplayName { get; set; }
        public string Did { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public int TtsSiid { get; set; }
        public int TtsAiid { get; set; }
        public bool IsOnline { get; set; }
        public bool IsEnabled { get; set; }
        public string ConcurrencyStamp { get; set; } = string.Empty;
    }

    public class MiHomeSpeakerGetListInput : PagedAndSortedResultRequestDto
    {
        public Guid? OwnerId { get; set; }
        public Guid? AccountId { get; set; }
        public bool? IsEnabled { get; set; }
        public string? Filter { get; set; }
    }

    public class SyncMiHomeSpeakersInputDto
    {
        [Required]
        public Guid AccountId { get; set; }

        public bool IncludeAllDevices { get; set; }
    }

    public class SyncMiHomeSpeakersResultDto
    {
        public int TotalCloudDevices { get; set; }
        public int AddedCount { get; set; }
        public int UpdatedCount { get; set; }
        public List<MiHomeSpeakerDto> Speakers { get; set; } = new();
    }

    public class UpdateMiHomeSpeakerDto : IHasConcurrencyStamp
    {
        [Required]
        [StringLength(MiHomeSpeakerConsts.MaxNameLength)]
        public string Name { get; set; } = string.Empty;

        [Range(1, 999)]
        public int TtsSiid { get; set; } = MiHomeSpeakerConsts.DefaultTtsSiid;

        [Range(1, 999)]
        public int TtsAiid { get; set; } = MiHomeSpeakerConsts.DefaultTtsAiid;

        public bool IsEnabled { get; set; } = true;

        [Required]
        public string ConcurrencyStamp { get; set; } = string.Empty;
    }

    public class SpeakMiHomeTextInputDto
    {
        [Required]
        [StringLength(MiHomeSpeakerConsts.MaxSpeechTextLength)]
        public string Text { get; set; } = string.Empty;
    }

    public interface IMiHomeSpeakerAppService : IApplicationService
    {
        Task<SyncMiHomeSpeakersResultDto> SyncFromCloudAsync(SyncMiHomeSpeakersInputDto input);
        Task<MiHomeSpeakerDto> GetAsync(Guid id);
        Task<PagedResultDto<MiHomeSpeakerDto>> GetListAsync(MiHomeSpeakerGetListInput input);
        Task<MiHomeSpeakerDto> UpdateAsync(Guid id, UpdateMiHomeSpeakerDto input);
        Task SpeakAsync(Guid id, SpeakMiHomeTextInputDto input);
        Task DeleteAsync(Guid id);
    }
}

namespace Gsx.MiHome.Integration
{
    public class MiHomeVoiceTargetDto
    {
        public Guid SpeakerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string Did { get; set; } = string.Empty;
        public bool IsOnline { get; set; }
    }

    public class MiHomeVoiceBroadcastInputDto
    {
        public Guid? TenantId { get; set; }
        public Guid OwnerId { get; set; }
        public List<Guid> SpeakerIds { get; set; } = new();

        [Required]
        [StringLength(MiHomeSpeakerConsts.MaxSpeechTextLength)]
        public string Text { get; set; } = string.Empty;

        public bool ThrowOnAnyFailure { get; set; }
    }

    public class MiHomeVoiceBroadcastFailureDto
    {
        public Guid SpeakerId { get; set; }
        public string SpeakerName { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
    }

    public class MiHomeVoiceBroadcastResultDto
    {
        public int TotalTargets { get; set; }
        public int SucceededCount { get; set; }
        public List<MiHomeVoiceBroadcastFailureDto> Failures { get; set; } = new();
    }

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
