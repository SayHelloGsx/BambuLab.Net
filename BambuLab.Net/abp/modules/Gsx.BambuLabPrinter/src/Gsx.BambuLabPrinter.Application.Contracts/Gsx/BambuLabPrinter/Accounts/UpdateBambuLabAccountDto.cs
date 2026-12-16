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
