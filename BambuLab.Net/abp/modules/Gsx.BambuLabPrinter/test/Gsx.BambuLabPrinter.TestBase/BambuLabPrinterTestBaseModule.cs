using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.Guids;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Threading;

namespace Gsx.BambuLabPrinter;

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(AbpTestBaseModule),
    typeof(AbpAuthorizationModule),
    typeof(AbpGuidsModule)
)]
public class BambuLabPrinterTestBaseModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.Replace(ServiceDescriptor.Transient<IPermissionChecker, ClaimAwareTestPermissionChecker>());
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        SeedTestData(context);
    }

    private static void SeedTestData(ApplicationInitializationContext context)
    {
        AsyncHelper.RunSync(async () =>
        {
            using var scope = context.ServiceProvider.CreateScope();
            await scope.ServiceProvider
                .GetRequiredService<IDataSeeder>()
                .SeedAsync();
        });
    }
}

public class ClaimAwareTestPermissionChecker : IPermissionChecker
{
    private readonly ICurrentPrincipalAccessor _principalAccessor;

    public ClaimAwareTestPermissionChecker(ICurrentPrincipalAccessor principalAccessor)
    {
        _principalAccessor = principalAccessor;
    }

    public Task<bool> IsGrantedAsync(string name)
    {
        return IsGrantedAsync(_principalAccessor.Principal, name);
    }

    public Task<bool> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string name)
    {
        if (claimsPrincipal == null)
        {
            return Task.FromResult(false);
        }

        if (name.EndsWith(".ManageAll", StringComparison.Ordinal))
        {
            return Task.FromResult(claimsPrincipal.HasClaim("TestGrantManageAll", "true"));
        }

        if (name.EndsWith(".Control", StringComparison.Ordinal) &&
            claimsPrincipal.HasClaim("TestDenyControl", "true"))
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(true);
    }

    public async Task<MultiplePermissionGrantResult> IsGrantedAsync(string[] names)
    {
        return await IsGrantedAsync(_principalAccessor.Principal, names);
    }

    public async Task<MultiplePermissionGrantResult> IsGrantedAsync(ClaimsPrincipal? claimsPrincipal, string[] names)
    {
        var result = new MultiplePermissionGrantResult();
        foreach (var name in names)
        {
            var granted = await IsGrantedAsync(claimsPrincipal, name);
            result.Result[name] = granted ? PermissionGrantResult.Granted : PermissionGrantResult.Prohibited;
        }
        return result;
    }
}
