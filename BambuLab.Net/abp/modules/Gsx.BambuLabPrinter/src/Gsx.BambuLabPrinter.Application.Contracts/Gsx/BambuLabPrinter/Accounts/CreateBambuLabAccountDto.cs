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
