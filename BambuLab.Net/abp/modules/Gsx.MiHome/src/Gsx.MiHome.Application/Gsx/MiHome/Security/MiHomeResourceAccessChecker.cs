using System;
using System.Threading;
using System.Threading.Tasks;
using Gsx.MiHome.Accounts;
using Gsx.MiHome.Permissions;
using Gsx.MiHome.Speakers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using MiHome.Sdk;
using MiHome.Sdk.Http;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Timing;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace Gsx.MiHome.Security;

public class MiHomeResourceAccessChecker : ITransientDependency
{
    private readonly ICurrentUser _currentUser;
    private readonly IAuthorizationService _authorizationService;

    public MiHomeResourceAccessChecker(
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

    public Task<bool> CanManageAllAccountsAsync() =>
        _authorizationService.IsGrantedAsync(MiHomePermissions.Accounts.ManageAll);

    public Task<bool> CanManageAllSpeakersAsync() =>
        _authorizationService.IsGrantedAsync(MiHomePermissions.Speakers.ManageAll);

    public async Task EnsureAccountAccessAsync(MiHomeAccount account)
    {
        var currentUserId = GetRequiredCurrentUserId();
        if (account.OwnerId == currentUserId || await CanManageAllAccountsAsync())
        {
            return;
        }

        throw new BusinessException(MiHomeErrorCodes.Accounts.AccessDenied);
    }

    public async Task EnsureSpeakerAccessAsync(MiHomeSpeaker speaker)
    {
        var currentUserId = GetRequiredCurrentUserId();
        if (speaker.OwnerId == currentUserId || await CanManageAllSpeakersAsync())
        {
            return;
        }

        throw new BusinessException(MiHomeErrorCodes.Speakers.AccessDenied);
    }

    public async Task<Guid?> ResolveEffectiveAccountOwnerFilterAsync(Guid? requestedOwnerId) =>
        await CanManageAllAccountsAsync() ? requestedOwnerId : GetRequiredCurrentUserId();

    public async Task<Guid?> ResolveEffectiveSpeakerOwnerFilterAsync(Guid? requestedOwnerId) =>
        await CanManageAllSpeakersAsync() ? requestedOwnerId : GetRequiredCurrentUserId();
}
