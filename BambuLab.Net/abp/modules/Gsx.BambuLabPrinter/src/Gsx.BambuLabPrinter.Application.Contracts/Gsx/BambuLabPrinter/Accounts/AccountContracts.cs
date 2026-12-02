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

public enum AccountBindResultStatus
{
    Succeeded = 0,
    VerificationCodeRequired = 1,
    TwoFactorRequired = 2
}

public class BambuLabAccountDto : ExtensibleAuditedEntityDto<Guid>, IHasConcurrencyStamp
{
    public Guid OwnerId { get; set; }
    public string Account { get; set; } = string.Empty;
    public BambuLabCloudTypeEnum CloudType { get; set; }
    public BambuAccountLoginMethod LoginMethod { get; set; }
    public string UserName { get; set; } = string.Empty;
    public bool HasValidSession { get; set; }
    public DateTime? TokenExpiresAtUtc { get; set; }
    public string ConcurrencyStamp { get; set; } = string.Empty;
}

public class BindBambuLabAccountResultDto
{
    public AccountBindResultStatus Status { get; set; }
    public string? TfaKey { get; set; }
    public BambuLabAccountDto? Account { get; set; }
}

public class SendBambuEmailCodeDto
{
    [Required]
    [StringLength(BambuLabAccountConsts.MaxAccountLength)]
    public string Email { get; set; } = string.Empty;

    public BambuLabCloudTypeEnum CloudType { get; set; } = BambuLabCloudTypeEnum.China;
}

public class CreateBambuLabAccountDto : IValidatableObject
{
    [Required]
    [StringLength(BambuLabAccountConsts.MaxAccountLength)]
    public string Account { get; set; } = string.Empty;

    public BambuLabCloudTypeEnum CloudType { get; set; } = BambuLabCloudTypeEnum.China;

    public BambuAccountLoginMethod LoginMethod { get; set; } = BambuAccountLoginMethod.Password;

    [DisableAuditing]
    public string? Password { get; set; }

    [DisableAuditing]
    public string? VerificationCode { get; set; }

    [DisableAuditing]
    public string? TfaKey { get; set; }

    [DisableAuditing]
    public string? TfaCode { get; set; }

    [DisableAuditing]
    public string? AccessToken { get; set; }

    [DisableAuditing]
    public string? RefreshToken { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        switch (LoginMethod)
        {
            case BambuAccountLoginMethod.Password:
                if (string.IsNullOrWhiteSpace(Password) &&
                    string.IsNullOrWhiteSpace(VerificationCode) &&
                    string.IsNullOrWhiteSpace(TfaCode))
                {
                    yield return new ValidationResult("Password is required for password login.", new[] { nameof(Password) });
                }
                break;

            case BambuAccountLoginMethod.EmailCode:
                if (string.IsNullOrWhiteSpace(VerificationCode))
                {
                    yield return new ValidationResult("Verification code is required for passwordless code login.", new[] { nameof(VerificationCode) });
                }
                break;

            case BambuAccountLoginMethod.AccessToken:
                if (string.IsNullOrWhiteSpace(AccessToken))
                {
                    yield return new ValidationResult("AccessToken is required for direct token binding.", new[] { nameof(AccessToken) });
                }
                break;
        }
    }
}

public class UpdateBambuLabAccountDto : IHasConcurrencyStamp, IValidatableObject
{
    public BambuAccountLoginMethod LoginMethod { get; set; } = BambuAccountLoginMethod.Password;

    [DisableAuditing]
    public string? Password { get; set; }

    [DisableAuditing]
    public string? VerificationCode { get; set; }

    [DisableAuditing]
    public string? TfaKey { get; set; }

    [DisableAuditing]
    public string? TfaCode { get; set; }

    [DisableAuditing]
    public string? AccessToken { get; set; }

    [DisableAuditing]
    public string? RefreshToken { get; set; }

    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (LoginMethod == BambuAccountLoginMethod.AccessToken && string.IsNullOrWhiteSpace(AccessToken))
        {
            yield return new ValidationResult("AccessToken is required.", new[] { nameof(AccessToken) });
        }
        else if (LoginMethod == BambuAccountLoginMethod.EmailCode && string.IsNullOrWhiteSpace(VerificationCode))
        {
            yield return new ValidationResult("VerificationCode is required.", new[] { nameof(VerificationCode) });
        }
        else if (LoginMethod == BambuAccountLoginMethod.Password &&
                 string.IsNullOrWhiteSpace(Password) &&
                 string.IsNullOrWhiteSpace(VerificationCode) &&
                 string.IsNullOrWhiteSpace(TfaCode))
        {
            yield return new ValidationResult("Password is required.", new[] { nameof(Password) });
        }
    }
}

public class ConcurrencyStampInputDto : IHasConcurrencyStamp
{
    [Required]
    public string ConcurrencyStamp { get; set; } = string.Empty;
}

public class BambuLabAccountGetListInput : PagedAndSortedResultRequestDto
{
    public string? Filter { get; set; }
    public Guid? OwnerId { get; set; }
}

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
