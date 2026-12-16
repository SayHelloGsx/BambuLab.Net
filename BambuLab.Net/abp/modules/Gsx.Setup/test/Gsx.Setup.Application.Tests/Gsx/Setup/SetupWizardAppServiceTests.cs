using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Gsx.Setup.Contributors;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Volo.Abp.Validation;
using Xunit;

namespace Gsx.Setup;

[DependsOn(
    typeof(SetupDomainTestModule),
    typeof(SetupApplicationModule)
)]
public class SetupApplicationTestModule : AbpModule
{
}

public class SetupWizardAppServiceTests : AbpIntegratedTest<SetupApplicationTestModule>, IDisposable
{
    private string? _tempDir;
    private FakeStepTracker? _tracker;

    private string TempDir => _tempDir ??= CreateTempDirectory();

    private FakeStepTracker Tracker => _tracker ??= new FakeStepTracker();

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gsx-setup-app-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        var tempPath = TempDir;
        services.Configure<SetupOptions>(opts =>
        {
            opts.ContentRootPath = tempPath;
            opts.ApplicationName = "AppTestHost";
        });

        services.AddSingleton(Tracker);
        services.AddTransient<ISetupStepContributor, FakeFirstStepContributor>();
        services.AddTransient<ISetupStepContributor, FakeSecondStepContributor>();
    }

    [Fact]
    public async Task ValidateStep_Should_Enforce_Automatic_Dto_Validation()
    {
        var appService = GetRequiredService<ISetupWizardAppService>();

        await Should.ThrowAsync<AbpValidationException>(() =>
            appService.ValidateStepAsync(new ValidateSetupStepInputDto
            {
                StepId = string.Empty
            }));
    }

    [Fact]
    public async Task FirstTimeWizardFlow_Should_Map_Schema_Enforce_ConcurrencyStamp_And_Lock_After_Completion()
    {
        var appService = GetRequiredService<ISetupWizardAppService>();
        var diagnostics = GetRequiredService<ISetupRuntimeDiagnostics>();
        diagnostics.EnterSafeMode("Initial DB missing");

        var schema = await appService.GetSchemaAsync();
        schema.Status.IsInitialized.ShouldBeFalse();
        schema.Status.IsDegradedSafeMode.ShouldBeTrue();
        schema.Steps.Count.ShouldBe(2);

        var stamp0 = schema.Status.ConcurrencyStamp;

        var step1Result = await appService.ApplyStepAsync(new ApplySetupStepInputDto
        {
            ConcurrencyStamp = stamp0,
            StepId = "step-db",
            Values = new Dictionary<string, string?> { ["Conn"] = "Data Source=unified.db" }
        });

        step1Result.Succeeded.ShouldBeTrue();
        step1Result.ConcurrencyStamp.ShouldNotBe(stamp0);

        // Using stale stamp0 on next update must throw AbpDbConcurrencyException.
        await Should.ThrowAsync<AbpDbConcurrencyException>(() =>
            appService.ApplyStepAsync(new ApplySetupStepInputDto
            {
                ConcurrencyStamp = stamp0,
                StepId = "step-admin",
                Values = new Dictionary<string, string?>
                {
                    ["AdminUser"] = "admin",
                    ["AdminSecret"] = "Secret#123",
                    ["Mode"] = "local"
                }
            }));

        // Using fresh stamp succeeds.
        var step2Result = await appService.ApplyStepAsync(new ApplySetupStepInputDto
        {
            ConcurrencyStamp = step1Result.ConcurrencyStamp,
            StepId = "step-admin",
            Values = new Dictionary<string, string?>
            {
                ["AdminUser"] = "admin",
                ["AdminSecret"] = "Secret#123",
                ["Mode"] = "local"
            }
        });
        step2Result.Succeeded.ShouldBeTrue();

        var completedStatus = await appService.CompleteSetupAsync(new CompleteSetupInputDto
        {
            ConcurrencyStamp = step2Result.ConcurrencyStamp
        });
        completedStatus.IsInitialized.ShouldBeTrue();

        // Post-init public GetStatusAsync redacts ConcurrencyStamp and SafeModeReason.
        var publicStatus = await appService.GetStatusAsync();
        publicStatus.IsInitialized.ShouldBeTrue();
        publicStatus.ConcurrencyStamp.ShouldBeEmpty();
        publicStatus.SafeModeReason.ShouldBeNull();
        publicStatus.IsDegradedSafeMode.ShouldBeFalse();

        // Post-init Web endpoints throw Setup:010001.
        var ex = await Should.ThrowAsync<BusinessException>(() => appService.GetSchemaAsync());
        ex.Code.ShouldBe(SetupErrorCodes.AlreadyInitializedWebLocked);
    }

    public override void Dispose()
    {
        base.Dispose();
        try
        {
            if (_tempDir != null && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup race.
        }
    }
}
