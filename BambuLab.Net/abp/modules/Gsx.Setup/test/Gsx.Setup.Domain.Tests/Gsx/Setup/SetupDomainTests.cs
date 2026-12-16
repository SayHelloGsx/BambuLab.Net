using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Contributors;
using Gsx.Setup.Protocol;
using Gsx.Setup.State;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Xunit;

namespace Gsx.Setup;

public class SetupDomainTests : AbpIntegratedTest<SetupDomainTestModule>, IDisposable
{
    private string? _tempDir;
    private FakeStepTracker? _tracker;

    private string TempDir => _tempDir ??= CreateTempDirectory();

    private FakeStepTracker Tracker => _tracker ??= new FakeStepTracker();

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"gsx-setup-domain-tests-{Guid.NewGuid():N}");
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
            opts.DataDirectory = "App_Data";
            opts.ApplicationName = "TestSystem";
        });

        services.AddSingleton(Tracker);
        // Register out of order (200 before 100) to verify deterministic Order sorting.
        services.AddTransient<ISetupStepContributor, FakeSecondStepContributor>();
        services.AddTransient<ISetupStepContributor, FakeFirstStepContributor>();
    }

    [Fact]
    public async Task GetSchema_Should_Order_Contributors_And_Scrub_Secrets()
    {
        var manager = GetRequiredService<SetupManager>();
        var schema = await manager.GetSchemaAsync(SetupExecutionChannel.WebWizard);

        schema.Status.IsInitialized.ShouldBeFalse();
        schema.Steps.Count.ShouldBe(2);
        schema.Steps[0].StepId.ShouldBe("step-db");
        schema.Steps[1].StepId.ShouldBe("step-admin");

        var secretField = schema.Steps[1].Fields.Find(f => f.Key == "AdminSecret");
        secretField.ShouldNotBeNull();
        secretField.IsSecret.ShouldBeTrue();
        secretField.CurrentValue.ShouldBeNull();
        secretField.DefaultValue.ShouldBeNull();
    }

    [Fact]
    public async Task Conditional_Visibility_Should_Skip_Hidden_Required_Field_And_Enforce_When_Visible()
    {
        var manager = GetRequiredService<SetupManager>();

        // Mode = local -> LdapHost is hidden, so omitting LdapHost must pass.
        var okLocal = await manager.ValidateStepAsync(
            SetupExecutionChannel.WebWizard,
            "step-admin",
            new Dictionary<string, string?>
            {
                ["AdminUser"] = "rootuser",
                ["AdminSecret"] = "StrongSecret!",
                ["Mode"] = "local"
            });
        okLocal.Succeeded.ShouldBeTrue();

        // Mode = ldap -> LdapHost is visible and required, so omitting LdapHost must fail.
        var failLdap = await manager.ValidateStepAsync(
            SetupExecutionChannel.WebWizard,
            "step-admin",
            new Dictionary<string, string?>
            {
                ["AdminUser"] = "rootuser",
                ["AdminSecret"] = "StrongSecret!",
                ["Mode"] = "ldap"
            });
        failLdap.Succeeded.ShouldBeFalse();
        failLdap.Issues.ShouldContain(i => i.FieldKey == "LdapHost");
    }

    [Fact]
    public async Task WebWizard_Should_Lock_Permanently_After_CompleteSetup_While_LocalCli_Remains_Allowed()
    {
        var manager = GetRequiredService<SetupManager>();
        var reloadCoordinator = GetRequiredService<ISetupHostReloadCoordinator>();
        Tracker.TriggerReloadOnFirstStep = true;

        var status0 = await manager.GetStatusAsync();

        // Attempting to complete before required steps are finished must throw Setup:010006.
        var incompleteEx = await Should.ThrowAsync<BusinessException>(
            () => manager.CompleteSetupAsync(SetupExecutionChannel.WebWizard, status0.ConcurrencyStamp));
        incompleteEx.Code.ShouldBe(SetupErrorCodes.RequiredStepsIncomplete);

        var r1 = await manager.ApplyStepAsync(
            SetupExecutionChannel.WebWizard,
            "step-db",
            status0.ConcurrencyStamp,
            new Dictionary<string, string?> { ["Conn"] = "Data Source=prod.db" });

        r1.Succeeded.ShouldBeTrue();
        r1.RequiresHostReload.ShouldBeTrue();
        reloadCoordinator.IsReloadPending.ShouldBeTrue();
        r1.ConcurrencyStamp.ShouldNotBe(status0.ConcurrencyStamp);

        var r2 = await manager.ApplyStepAsync(
            SetupExecutionChannel.WebWizard,
            "step-admin",
            r1.ConcurrencyStamp,
            new Dictionary<string, string?>
            {
                ["AdminUser"] = "initadmin",
                ["AdminSecret"] = "Pass#1234",
                ["Mode"] = "local"
            },
            completeSetupAfterApply: true);

        r2.Succeeded.ShouldBeTrue();
        r2.IsInitialized.ShouldBeTrue();

        // WebWizard must now be permanently locked across all read/mutation methods.
        var lockSchemaEx = await Should.ThrowAsync<BusinessException>(
            () => manager.GetSchemaAsync(SetupExecutionChannel.WebWizard));
        lockSchemaEx.Code.ShouldBe(SetupErrorCodes.AlreadyInitializedWebLocked);

        var lockApplyEx = await Should.ThrowAsync<BusinessException>(
            () => manager.ApplyStepAsync(
                SetupExecutionChannel.WebWizard,
                "step-admin",
                r2.ConcurrencyStamp,
                new Dictionary<string, string?>
                {
                    ["AdminUser"] = "hacker",
                    ["AdminSecret"] = "Hack#1234"
                }));
        lockApplyEx.Code.ShouldBe(SetupErrorCodes.AlreadyInitializedWebLocked);

        // LocalCli MUST still be able to inspect and reset forgotten admin credentials!
        var cliSchema = await manager.GetSchemaAsync(SetupExecutionChannel.LocalCli);
        cliSchema.Status.IsInitialized.ShouldBeTrue();

        var cliReset = await manager.ApplyStepAsync(
            SetupExecutionChannel.LocalCli,
            "step-admin",
            cliSchema.Status.ConcurrencyStamp,
            new Dictionary<string, string?>
            {
                // Notice AdminUser is omitted here: LocalCli backfills existing CurrentValue ("initadmin")!
                ["AdminSecret"] = "RecoveredPass#9999"
            });

        cliReset.Succeeded.ShouldBeTrue();
        Tracker.AppliedSecondStepValues["AdminUser"].ShouldBe("initadmin");
        Tracker.AppliedSecondStepValues["AdminSecret"].ShouldBe("RecoveredPass#9999");
    }

    [Fact]
    public async Task StateStore_Should_Throw_AbpDbConcurrencyException_On_Stale_Stamp()
    {
        var store = GetRequiredService<ISetupStateStore>();

        var snapshotA = await store.GetAsync();
        var snapshotB = await store.GetAsync();

        snapshotA.MarkStepCompleted("step-db", DateTime.UtcNow, SetupExecutionChannel.WebWizard);
        var savedA = await store.SaveAsync(snapshotA, snapshotA.ConcurrencyStamp);
        savedA.ConcurrencyStamp.ShouldNotBe(snapshotA.ConcurrencyStamp);

        snapshotB.MarkStepCompleted("step-admin", DateTime.UtcNow, SetupExecutionChannel.LocalCli);
        await Should.ThrowAsync<AbpDbConcurrencyException>(
            () => store.SaveAsync(snapshotB, snapshotB.ConcurrencyStamp));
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
            // Ignore temp folder cleanup race.
        }
    }
}
