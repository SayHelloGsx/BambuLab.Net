using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Setup.Localization;
using Gsx.Setup;
using Gsx.Setup.Contributors;
using Gsx.Setup.Protocol;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Localization;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Guids;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using IdentityRole = Volo.Abp.Identity.IdentityRole;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace Gsx.BambuLabPrinter.Setup.Contributors;

public class AdminAccountSetupStepContributor : ISetupStepContributor, ITransientDependency
{
    public const string StepIdentifier = "admin-account";
    public const string UserNameFieldKey = "UserName";
    public const string EmailFieldKey = "Email";
    public const string PasswordFieldKey = "Password";
    public const string ConfirmPasswordFieldKey = "ConfirmPassword";
    public const string AdminRoleName = "admin";
    public const string DefaultAdminUserName = "admin";
    public const string DefaultAdminEmail = "admin@abp.io";

    private readonly IdentityUserManager _userManager;
    private readonly IdentityRoleManager _roleManager;
    private readonly IIdentityUserRepository _userRepository;
    private readonly IDataSeeder _dataSeeder;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ICurrentTenant _currentTenant;
    private readonly IGuidGenerator _guidGenerator;
    private readonly ISetupRuntimeDiagnostics _diagnostics;
    private readonly IStringLocalizer<BambuLabPrinterSetupResource> _localizer;

    public AdminAccountSetupStepContributor(
        IdentityUserManager userManager,
        IdentityRoleManager roleManager,
        IIdentityUserRepository userRepository,
        IDataSeeder dataSeeder,
        IUnitOfWorkManager unitOfWorkManager,
        ICurrentTenant currentTenant,
        IGuidGenerator guidGenerator,
        ISetupRuntimeDiagnostics diagnostics,
        IStringLocalizer<BambuLabPrinterSetupResource> localizer)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _userRepository = userRepository;
        _dataSeeder = dataSeeder;
        _unitOfWorkManager = unitOfWorkManager;
        _currentTenant = currentTenant;
        _guidGenerator = guidGenerator;
        _diagnostics = diagnostics;
        _localizer = localizer;
    }

    public virtual string StepId => StepIdentifier;

    public virtual int Order => 200;

    public virtual bool IsRequired => true;

    public virtual bool AllowWebSetup => true;

    public virtual bool AllowCliReconfigure => true;

    public virtual async Task<SetupStepDescriptorModel> DescribeAsync(
        SetupDescribeContext context,
        CancellationToken cancellationToken = default)
    {
        var (currentUserName, currentEmail, hasExistingPassword) = await TryInspectExistingAdminAsync(cancellationToken);

        var fields = new List<SetupFieldDescriptorModel>
        {
            new()
            {
                Key = UserNameFieldKey,
                DisplayName = _localizer["Field:AdminUserName"].Value,
                Description = _localizer["Field:AdminUserNameDesc"].Value,
                Placeholder = DefaultAdminUserName,
                InputType = SetupFieldInputType.Text,
                IsRequired = true,
                MinLength = 2,
                MaxLength = IdentityUserConsts.MaxUserNameLength,
                CurrentValue = currentUserName,
                DefaultValue = DefaultAdminUserName
            },
            new()
            {
                Key = EmailFieldKey,
                DisplayName = _localizer["Field:AdminEmail"].Value,
                Description = _localizer["Field:AdminEmailDesc"].Value,
                Placeholder = DefaultAdminEmail,
                InputType = SetupFieldInputType.Text,
                IsRequired = true,
                MaxLength = IdentityUserConsts.MaxEmailLength,
                CurrentValue = currentEmail,
                DefaultValue = DefaultAdminEmail
            },
            new()
            {
                Key = PasswordFieldKey,
                DisplayName = _localizer["Field:AdminPassword"].Value,
                Description = _localizer["Field:AdminPasswordDesc"].Value,
                InputType = SetupFieldInputType.Password,
                IsRequired = true,
                IsSecret = true,
                HasExistingValue = hasExistingPassword,
                MinLength = 6,
                MaxLength = 128
            }
        };

        if (context.Channel == SetupExecutionChannel.WebWizard)
        {
            fields.Add(new SetupFieldDescriptorModel
            {
                Key = ConfirmPasswordFieldKey,
                DisplayName = _localizer["Field:AdminConfirmPassword"].Value,
                Description = _localizer["Field:AdminConfirmPasswordDesc"].Value,
                InputType = SetupFieldInputType.Password,
                IsRequired = true,
                IsSecret = true,
                HasExistingValue = hasExistingPassword,
                MinLength = 6,
                MaxLength = 128
            });
        }

        return new SetupStepDescriptorModel
        {
            StepId = StepId,
            Order = Order,
            Title = _localizer["Step:Admin:Title"].Value,
            Description = _localizer["Step:Admin:Description"].Value,
            IsRequired = IsRequired,
            Fields = fields
        };
    }

    public virtual async Task<SetupValidationResultModel> ValidateAndTestAsync(
        SetupExecutionContext context,
        CancellationToken cancellationToken = default)
    {
        var userName = context.GetString(UserNameFieldKey)?.Trim();
        var email = context.GetString(EmailFieldKey)?.Trim();
        var password = context.GetString(PasswordFieldKey);
        var confirmPassword = context.GetString(ConfirmPasswordFieldKey);

        if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email))
        {
            return SetupValidationResultModel.FieldError(
                EmailFieldKey,
                _localizer["Admin:InvalidEmail"].Value,
                "InvalidEmail");
        }

        var (_, _, hasExistingPassword) = await TryInspectExistingAdminAsync(cancellationToken);

        if (string.IsNullOrEmpty(password))
        {
            if (!hasExistingPassword)
            {
                return SetupValidationResultModel.FieldError(
                    PasswordFieldKey,
                    _localizer["Admin:PasswordRequired"].Value,
                    "PasswordRequired");
            }

            return SetupValidationResultModel.Success(_localizer["Admin:ValidationPassed"].Value);
        }

        if (context.Channel == SetupExecutionChannel.WebWizard ||
            context.ContainsKey(ConfirmPasswordFieldKey))
        {
            if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
            {
                return SetupValidationResultModel.FieldError(
                    ConfirmPasswordFieldKey,
                    _localizer["Admin:PasswordMismatch"].Value,
                    "PasswordMismatch");
            }
        }

        var candidateUser = new IdentityUser(
            _guidGenerator.Create(),
            string.IsNullOrWhiteSpace(userName) ? DefaultAdminUserName : userName!,
            email,
            tenantId: null);

        var passwordIssues = new List<SetupValidationIssueModel>();
        foreach (var validator in _userManager.PasswordValidators)
        {
            var check = await validator.ValidateAsync(_userManager, candidateUser, password);
            if (!check.Succeeded)
            {
                foreach (var err in check.Errors)
                {
                    passwordIssues.Add(new SetupValidationIssueModel
                    {
                        FieldKey = PasswordFieldKey,
                        Code = err.Code,
                        Message = err.Description
                    });
                }
            }
        }

        if (passwordIssues.Count > 0)
        {
            return SetupValidationResultModel.Failure(passwordIssues[0].Message, passwordIssues);
        }

        return SetupValidationResultModel.Success(_localizer["Admin:ValidationPassed"].Value);
    }

    public virtual async Task<SetupContributorApplyResult> ApplyAsync(
        SetupExecutionContext context,
        CancellationToken cancellationToken = default)
    {
        var userName = context.GetRequiredString(UserNameFieldKey).Trim();
        var email = context.GetRequiredString(EmailFieldKey).Trim();
        var password = context.GetString(PasswordFieldKey);

        using (_currentTenant.Change(null))
        {
            // Step 1: Only run full IDataSeeder bootstrap when the 'admin' role or admin user does not exist yet.
            var existingAdminBeforeSeed = await FindPrimaryAdminUserInNewUowAsync(userName, cancellationToken);
            if (existingAdminBeforeSeed == null && !string.IsNullOrEmpty(password))
            {
                var seedContext = new DataSeedContext(null)
                    .WithProperty(IdentityDataSeedContributor.AdminEmailPropertyName, email)
                    .WithProperty(IdentityDataSeedContributor.AdminPasswordPropertyName, password);

                await _dataSeeder.SeedAsync(seedContext);
            }

            // Step 2: Reconcile exact target administrator username, email, password hash, lockout, and role.
            using var uow = _unitOfWorkManager.Begin(requiresNew: true);

            var adminRole = await _roleManager.FindByNameAsync(AdminRoleName);
            if (adminRole == null)
            {
                adminRole = new IdentityRole(_guidGenerator.Create(), AdminRoleName, tenantId: null)
                {
                    IsStatic = true,
                    IsPublic = true
                };
                EnsureIdentitySucceeded(await _roleManager.CreateAsync(adminRole));
            }

            var targetUser = await LocatePrimaryAdminUserAsync(userName, email, cancellationToken);
            if (targetUser == null)
            {
                if (string.IsNullOrEmpty(password))
                {
                    return SetupContributorApplyResult.Failure(_localizer["Admin:PasswordRequired"].Value);
                }

                targetUser = new IdentityUser(_guidGenerator.Create(), userName, email, tenantId: null);
                EnsureIdentitySucceeded(await _userManager.CreateAsync(targetUser, password));
            }
            else
            {
                if (!string.Equals(targetUser.UserName, userName, StringComparison.Ordinal))
                {
                    EnsureIdentitySucceeded(await _userManager.SetUserNameAsync(targetUser, userName));
                }

                if (!string.Equals(targetUser.Email, email, StringComparison.OrdinalIgnoreCase))
                {
                    EnsureIdentitySucceeded(await _userManager.SetEmailAsync(targetUser, email));
                }

                if (!string.IsNullOrEmpty(password))
                {
                    if (await _userManager.HasPasswordAsync(targetUser))
                    {
                        EnsureIdentitySucceeded(await _userManager.RemovePasswordAsync(targetUser));
                    }

                    EnsureIdentitySucceeded(await _userManager.AddPasswordAsync(targetUser, password));
                }

                // Unlock account and rotate security stamp so stale/compromised tokens are invalidated.
                await _userManager.SetLockoutEndDateAsync(targetUser, null);
                await _userManager.ResetAccessFailedCountAsync(targetUser);
                await _userManager.UpdateSecurityStampAsync(targetUser);
                EnsureIdentitySucceeded(await _userManager.UpdateAsync(targetUser));
            }

            if (!await _userManager.IsInRoleAsync(targetUser, AdminRoleName))
            {
                EnsureIdentitySucceeded(await _userManager.AddToRoleAsync(targetUser, AdminRoleName));
            }

            await uow.CompleteAsync(cancellationToken);
        }

        return SetupContributorApplyResult.Success(
            _localizer["Admin:AppliedSuccess", userName].Value,
            requiresHostReload: false);
    }

    private async Task<(string? UserName, string? Email, bool HasPassword)> TryInspectExistingAdminAsync(
        CancellationToken cancellationToken)
    {
        if (_diagnostics.IsDegradedSafeMode)
        {
            return (null, null, false);
        }

        try
        {
            using (_currentTenant.Change(null))
            using (var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false))
            {
                var admin = await LocatePrimaryAdminUserAsync(
                    preferredUserName: DefaultAdminUserName,
                    preferredEmail: null,
                    cancellationToken);

                await uow.CompleteAsync(cancellationToken);

                if (admin == null)
                {
                    return (null, null, false);
                }

                return (admin.UserName, admin.Email, !string.IsNullOrEmpty(admin.PasswordHash));
            }
        }
        catch
        {
            // Database may not be configured or migrated yet during Step 1.
            return (null, null, false);
        }
    }

    private async Task<IdentityUser?> FindPrimaryAdminUserInNewUowAsync(
        string preferredUserName,
        CancellationToken cancellationToken)
    {
        try
        {
            using var uow = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false);
            var found = await LocatePrimaryAdminUserAsync(preferredUserName, null, cancellationToken);
            await uow.CompleteAsync(cancellationToken);
            return found;
        }
        catch
        {
            return null;
        }
    }

    private async Task<IdentityUser?> LocatePrimaryAdminUserAsync(
        string? preferredUserName,
        string? preferredEmail,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(preferredUserName))
        {
            var byName = await _userManager.FindByNameAsync(preferredUserName!);
            if (byName != null)
            {
                return byName;
            }
        }

        var adminsInRole = await _userManager.GetUsersInRoleAsync(AdminRoleName);
        if (adminsInRole.Count > 0)
        {
            var defaultNamed = adminsInRole.FirstOrDefault(
                u => string.Equals(u.UserName, DefaultAdminUserName, StringComparison.OrdinalIgnoreCase));
            return defaultNamed ?? adminsInRole.OrderBy(u => u.CreationTime).First();
        }

        if (!string.IsNullOrWhiteSpace(preferredEmail))
        {
            var byEmail = await _userManager.FindByEmailAsync(preferredEmail!);
            if (byEmail != null)
            {
                return byEmail;
            }
        }

        var fallbackDefault = await _userRepository.FindByNormalizedUserNameAsync(
            _userManager.NormalizeName(DefaultAdminUserName),
            includeDetails: true,
            cancellationToken: cancellationToken);

        return fallbackDefault;
    }

    private static void EnsureIdentitySucceeded(IdentityResult result)
    {
        if (result.Succeeded)
        {
            return;
        }

        var reasons = string.Join("; ", result.Errors.Select(e => e.Description));
        throw new InvalidOperationException(reasons);
    }
}
