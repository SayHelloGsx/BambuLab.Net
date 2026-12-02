using System;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Users;

namespace Gsx.BambuLabPrinter.Security;

public interface IBambuCredentialProtector
{
    string? Encrypt(string? plainText);
    string? Decrypt(string? cipherText);
}

public class BambuCredentialProtector : IBambuCredentialProtector, ITransientDependency
{
    private readonly IStringEncryptionService _encryptionService;

    public BambuCredentialProtector(IStringEncryptionService encryptionService)
    {
        _encryptionService = encryptionService;
    }

    public string? Encrypt(string? plainText)
    {
        if (string.IsNullOrWhiteSpace(plainText))
        {
            return null;
        }

        return _encryptionService.Encrypt(plainText);
    }

    public string? Decrypt(string? cipherText)
    {
        if (string.IsNullOrWhiteSpace(cipherText))
        {
            return null;
        }

        return _encryptionService.Decrypt(cipherText);
    }
}

public class BambuResourceAccessChecker : ITransientDependency
{
    private readonly ICurrentUser _currentUser;
    private readonly IAuthorizationService _authorizationService;

    public BambuResourceAccessChecker(
        ICurrentUser currentUser,
        IAuthorizationService authorizationService)
    {
        _currentUser = currentUser;
        _authorizationService = authorizationService;
    }

    public Guid GetRequiredCurrentUserId()
    {
        if (!_currentUser.Id.HasValue)
        {
            throw new AbpAuthorizationException("Current user is not authenticated.");
        }

        return _currentUser.Id.Value;
    }

    public async Task<bool> CanManageAllAccountsAsync()
    {
        return await _authorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Accounts.ManageAll);
    }

    public async Task<bool> CanManageAllDevicesAsync()
    {
        return await _authorizationService.IsGrantedAsync(BambuLabPrinterPermissions.Devices.ManageAll);
    }

    public async Task EnsureAccountAccessAsync(BambuLabAccount account)
    {
        var currentUserId = GetRequiredCurrentUserId();
        if (account.OwnerId == currentUserId)
        {
            return;
        }

        if (await CanManageAllAccountsAsync())
        {
            return;
        }

        throw new BusinessException(BambuLabPrinterErrorCodes.Accounts.NotOwner);
    }

    public async Task EnsureDeviceAccessAsync(Device device)
    {
        var currentUserId = GetRequiredCurrentUserId();
        if (device.OwnerId == currentUserId)
        {
            return;
        }

        if (await CanManageAllDevicesAsync())
        {
            return;
        }

        throw new BusinessException(BambuLabPrinterErrorCodes.Devices.NotOwner);
    }

    public async Task<Guid?> ResolveEffectiveAccountOwnerFilterAsync(Guid? requestedOwnerId)
    {
        if (await CanManageAllAccountsAsync())
        {
            return requestedOwnerId;
        }

        return GetRequiredCurrentUserId();
    }

    public async Task<Guid?> ResolveEffectiveDeviceOwnerFilterAsync(Guid? requestedOwnerId)
    {
        if (await CanManageAllDevicesAsync())
        {
            return requestedOwnerId;
        }

        return GetRequiredCurrentUserId();
    }
}
