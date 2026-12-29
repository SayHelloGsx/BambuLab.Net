using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.EntityFrameworkCore;
using Gsx.BambuLabPrinter.Migrations;
using Gsx.BambuLabPrinter.Setup.Contributors;
using Gsx.BambuLabPrinter.Setup.Database;
using Gsx.Setup;
using Gsx.Setup.Cli;
using Gsx.Setup.Hosting;
using Gsx.Setup.Protocol;
using Gsx.Setup.Web;
using Gsx.Setup.Web.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Autofac;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Xunit;

namespace Gsx.BambuLabPrinter.Setup;

public class BambuLabPrinterSetupBridgeAndCliTests : AbpIntegratedTest<BambuLabPrinterSetupTestModule>, IDisposable
{
    private string? _tempHostDir;
    private AbpUnitTestSqliteConnection? _inMemoryConnection;

    private string TempHostDir => _tempHostDir ??= CreateTempHostDirectory();

    private AbpUnitTestSqliteConnection InMemoryConnection => _inMemoryConnection ??= CreateInMemorySqliteDatabase();

    private static string CreateTempHostDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"gsx-bridge-cli-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static AbpUnitTestSqliteConnection CreateInMemorySqliteDatabase()
    {
        var conn = new AbpUnitTestSqliteConnection("Data Source=:memory:");
        conn.Open();

        using var initCtx = new BridgeIntegrationTestDbContext(
            new DbContextOptionsBuilder<BridgeIntegrationTestDbContext>()
                .UseSqlite(conn)
                .Options);
        initCtx.GetService<IRelationalDatabaseCreator>().CreateTables();
        return conn;
    }

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    protected override void BeforeAddApplication(IServiceCollection services)
    {
        var tempDir = TempHostDir;
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Sqlite",
                ["ConnectionStrings:Default"] = $"Data Source={Path.Combine(tempDir, "initial.db")}"
            })
            .Build();

        services.ReplaceConfiguration(config);
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        var tempDir = TempHostDir;
        var sqliteConn = InMemoryConnection;

        services.Configure<SetupOptions>(opts =>
        {
            opts.ContentRootPath = tempDir;
            opts.DataDirectory = "App_Data";
            opts.ApplicationName = "BambuLab.Net";
            // Managed explicitly inside IPC test methods to guarantee clean lifecycle.
            opts.EnableIpcServer = false;
        });

        services.Configure<BambuLabPrinterSetupOptions>(opts =>
        {
            opts.UseDbContext<BridgeIntegrationTestDbContext>(dbOpts => new BridgeIntegrationTestDbContext(dbOpts));
        });

        services.Configure<AbpDbContextOptions>(opts =>
        {
            opts.Configure(ctx => ctx.DbContextOptions.UseSqlite(sqliteConn));
        });
    }

    [Fact]
    public async Task DatabaseStep_Should_Validate_MaskSecrets_CreateSqliteTables_WriteConfig_And_RequestReload()
    {
        var manager = GetRequiredService<SetupManager>();
        var status = await manager.GetStatusAsync();

        // 1. Invalid provider must fail validation cleanly.
        var badProvider = await manager.ValidateStepAsync(
            SetupExecutionChannel.WebWizard,
            DatabaseSetupStepContributor.StepIdentifier,
            new Dictionary<string, string?>
            {
                [DatabaseSetupStepContributor.ProviderFieldKey] = "NonExistentDb",
                [DatabaseSetupStepContributor.ConnectionStringFieldKey] = "Data Source=foo.db"
            });
        badProvider.Succeeded.ShouldBeFalse();

        // 2. Apply a brand-new SQLite database path relative to ContentRootPath.
        var targetDbPath = Path.Combine(TempHostDir, "data", "newly_created.db");
        var applyResult = await manager.ApplyStepAsync(
            SetupExecutionChannel.WebWizard,
            DatabaseSetupStepContributor.StepIdentifier,
            status.ConcurrencyStamp,
            new Dictionary<string, string?>
            {
                [DatabaseSetupStepContributor.ProviderFieldKey] = SqliteSetupDatabaseProvider.ProviderName,
                [DatabaseSetupStepContributor.ConnectionStringFieldKey] = "Data Source=data/newly_created.db"
            });

        applyResult.Succeeded.ShouldBeTrue(applyResult.Message ?? "Apply failed with no message");
        applyResult.RequiresHostReload.ShouldBeTrue();
        File.Exists(targetDbPath).ShouldBeTrue();

        // Verify AbpUsers table was initialized in the newly created SQLite file.
        await using (var checkConn = new SqliteConnection($"Data Source={targetDbPath}"))
        {
            await checkConn.OpenAsync();
            await using var cmd = checkConn.CreateCommand();
            cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name='AbpUsers';";
            var tableName = (string?)await cmd.ExecuteScalarAsync();
            tableName.ShouldBe("AbpUsers");
        }

        // Verify App_Data/appsettings.setup.json was written atomically.
        var setupJsonPath = Path.Combine(TempHostDir, "App_Data", "appsettings.setup.json");
        File.Exists(setupJsonPath).ShouldBeTrue();
        var rootNode = JsonNode.Parse(await File.ReadAllTextAsync(setupJsonPath));
        rootNode?["Database"]?["Provider"]?.GetValue<string>().ShouldBe("Sqlite");
        rootNode?["ConnectionStrings"]?["Default"]?.GetValue<string>().ShouldContain("newly_created.db");

        // Verify PostgreSqlSetupDatabaseProvider does not misclassify non-PostgreSQL DbContext migrations.
        using (var checkCtx = new BridgeIntegrationTestDbContext(
                   new DbContextOptionsBuilder<BridgeIntegrationTestDbContext>()
                       .UseSqlite(InMemoryConnection)
                       .Options))
        {
            PostgreSqlSetupDatabaseProvider.HasPostgreSqlMigrations(checkCtx).ShouldBeFalse();
        }

        // Verify connection string password masking helper never leaks Password/Pwd values.
        var masked = SetupIpcFraming.MaskConnectionStringSecrets(
            "Host=127.0.0.1;Database=app;Username=postgres;Password=MyTopSecretPassword!;Port=5432");
        masked.ShouldNotContain("MyTopSecretPassword!");
        masked.ShouldContain("Password=******");
    }

    [Fact]
    public async Task UnifiedMigrationsAssemblies_SqliteAndPostgreSql_Coexist_And_Migrate_Independently()
    {
        var setupOptions = new BambuLabPrinterSetupOptions();
        setupOptions.UseDbContext<UnifiedDbContext>(opts => new UnifiedDbContext(opts));
        setupOptions.MapMigrationsAssembly(
            SqliteSetupDatabaseProvider.ProviderName,
            BambuLabPrinterSqliteMigrationsConsts.AssemblyName);
        setupOptions.MapMigrationsAssembly(
            PostgreSqlSetupDatabaseProvider.ProviderName,
            BambuLabPrinterPostgreSqlMigrationsConsts.AssemblyName);

        // 1. SQLite provider executes Unified.Migrations.Sqlite via MigrateAsync() and populates __EFMigrationsHistory
        var sqliteProvider = new SqliteSetupDatabaseProvider();
        var sqliteDbFile = Path.Combine(TempHostDir, "unified_migrated.db");
        var sqliteBuilder = setupOptions.DbContextOptionsBuilderFactory();
        sqliteProvider.ConfigureDbContextBuilder(
            sqliteBuilder,
            $"Data Source={sqliteDbFile}",
            setupOptions.GetMigrationsAssemblyOrNull(SqliteSetupDatabaseProvider.ProviderName));

        await using (var sqliteCtx = (UnifiedDbContext)setupOptions.DbContextFactory!(sqliteBuilder.Options))
        {
            var sqliteMigrations = sqliteCtx.Database.GetMigrations().ToList();
            sqliteMigrations.ShouldContain(m => m.EndsWith("_InitialSqlite", StringComparison.Ordinal));
            sqliteMigrations.ShouldContain(m => m.EndsWith("_AddNotificationRuleCultureNameSqlite", StringComparison.Ordinal));
            sqliteMigrations.ShouldContain(m => m.EndsWith("_AddNotificationRuleScheduleCronAndTimeZoneSqlite", StringComparison.Ordinal));
            sqliteMigrations.ShouldContain(m => m.EndsWith("_AddNotificationRuleProgressThresholdsSqlite", StringComparison.Ordinal));
            sqliteMigrations.ShouldNotContain(m => m.Contains("PostgreSql", StringComparison.OrdinalIgnoreCase));

            await sqliteProvider.InitializeSchemaAsync(sqliteCtx);
        }

        await using (var checkConn = new SqliteConnection($"Data Source={sqliteDbFile}"))
        {
            await checkConn.OpenAsync();

            await using var historyCmd = checkConn.CreateCommand();
            historyCmd.CommandText = "SELECT COUNT(*) FROM __EFMigrationsHistory;";
            var appliedCount = Convert.ToInt32(await historyCmd.ExecuteScalarAsync());
            appliedCount.ShouldBe(4);

            await using var colCmd = checkConn.CreateCommand();
            colCmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('BambuLabPrinterDeviceNotificationRules') WHERE name IN ('CultureName', 'ActiveScheduleCron', 'TimeZoneId', 'ProgressThresholds');";
            var matchingCols = Convert.ToInt32(await colCmd.ExecuteScalarAsync());
            matchingCols.ShouldBe(4);
        }

        // 2. PostgreSQL provider resolves Unified.Migrations.PostgreSql cleanly without seeing SQLite migrations
        var pgProvider = new PostgreSqlSetupDatabaseProvider();
        var pgBuilder = setupOptions.DbContextOptionsBuilderFactory();
        pgProvider.ConfigureDbContextBuilder(
            pgBuilder,
            pgProvider.DefaultConnectionStringExample,
            setupOptions.GetMigrationsAssemblyOrNull(PostgreSqlSetupDatabaseProvider.ProviderName));

        await using (var pgCtx = (UnifiedDbContext)setupOptions.DbContextFactory!(pgBuilder.Options))
        {
            PostgreSqlSetupDatabaseProvider.HasPostgreSqlMigrations(pgCtx).ShouldBeTrue();

            var pgMigrations = pgCtx.Database.GetMigrations().ToList();
            pgMigrations.ShouldContain(m => m.EndsWith("_InitialPostgreSql", StringComparison.Ordinal));
            pgMigrations.ShouldContain(m => m.EndsWith("_AddNotificationRuleScheduleCronAndTimeZonePostgreSql", StringComparison.Ordinal));
            pgMigrations.ShouldContain(m => m.EndsWith("_AddNotificationRuleProgressThresholdsPostgreSql", StringComparison.Ordinal));
            pgMigrations.ShouldNotContain(m => m.Contains("Sqlite", StringComparison.OrdinalIgnoreCase));

            var pgMigrationSql = pgCtx.GetService<IMigrator>().GenerateScript();
            pgMigrationSql.ShouldContain("\"BambuLabPrinterDeviceNotificationRules\"");
            pgMigrationSql.ShouldContain("\"CultureName\" character varying(32)");
            pgMigrationSql.ShouldContain("\"ActiveScheduleCron\" character varying(256)");
            pgMigrationSql.ShouldContain("\"TimeZoneId\" character varying(64)");
            pgMigrationSql.ShouldContain("\"ProgressThresholds\" character varying(512)");
            pgMigrationSql.ShouldContain("\"__EFMigrationsHistory\"");
        }
    }

    [Fact]
    public async Task FullLifecycle_WebWizardInit_WebLockdown_And_LocalCliIpc_ResetForgottenAdminAccountAndPassword()
    {
        var wizardAppService = GetRequiredService<ISetupWizardAppService>();

        // 1. Before initialization, no default weak-password 'admin' user exists.
        await WithUnitOfWorkAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<IdentityUserManager>();
            var preUser = await userManager.FindByNameAsync("admin");
            preUser.ShouldBeNull();
        });

        // 2. First-time Web Wizard configures database & custom initial admin ('founder_admin').
        var schema = await wizardAppService.GetSchemaAsync();
        schema.Steps.ShouldContain(s => s.StepId == DatabaseSetupStepContributor.StepIdentifier);
        schema.Steps.ShouldContain(s => s.StepId == AdminAccountSetupStepContributor.StepIdentifier);

        var dbRes = await wizardAppService.ApplyStepAsync(new ApplySetupStepInputDto
        {
            ConcurrencyStamp = schema.Status.ConcurrencyStamp,
            StepId = DatabaseSetupStepContributor.StepIdentifier,
            Values = new Dictionary<string, string?>
            {
                [DatabaseSetupStepContributor.ProviderFieldKey] = "Sqlite",
                [DatabaseSetupStepContributor.ConnectionStringFieldKey] = $"Data Source={Path.Combine(TempHostDir, "initial.db")}"
            }
        });
        dbRes.Succeeded.ShouldBeTrue(dbRes.Message ?? "dbRes failed with no message");

        // Password mismatch on Web Wizard must be rejected.
        var mismatchRes = await wizardAppService.ValidateStepAsync(new ValidateSetupStepInputDto
        {
            StepId = AdminAccountSetupStepContributor.StepIdentifier,
            Values = new Dictionary<string, string?>
            {
                ["UserName"] = "founder_admin",
                ["Email"] = "founder@bambulab.local",
                ["Password"] = "FounderPass#2026",
                ["ConfirmPassword"] = "WrongConfirm#2026"
            }
        });
        mismatchRes.Succeeded.ShouldBeFalse();

        // Valid initial admin credentials + CompleteSetupAfterApply = true.
        var adminRes = await wizardAppService.ApplyStepAsync(new ApplySetupStepInputDto
        {
            ConcurrencyStamp = dbRes.ConcurrencyStamp,
            StepId = AdminAccountSetupStepContributor.StepIdentifier,
            Values = new Dictionary<string, string?>
            {
                ["UserName"] = "founder_admin",
                ["Email"] = "founder@bambulab.local",
                ["Password"] = "FounderPass#2026",
                ["ConfirmPassword"] = "FounderPass#2026"
            },
            CompleteSetupAfterApply = true
        });
        adminRes.Succeeded.ShouldBeTrue();
        adminRes.IsInitialized.ShouldBeTrue();

        string originalSecurityStamp = string.Empty;
        await WithUnitOfWorkAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<IdentityUserManager>();
            var admin = await userManager.FindByNameAsync("founder_admin");
            admin.ShouldNotBeNull();
            admin.Email.ShouldBe("founder@bambulab.local");
            (await userManager.CheckPasswordAsync(admin, "FounderPass#2026")).ShouldBeTrue();
            (await userManager.IsInRoleAsync(admin, "admin")).ShouldBeTrue();
            originalSecurityStamp = admin.SecurityStamp;

            // Simulate user getting locked out after forgetting credentials!
            await userManager.SetLockoutEnabledAsync(admin, true);
            await userManager.SetLockoutEndDateAsync(admin, DateTimeOffset.UtcNow.AddHours(2));
            (await userManager.IsLockedOutAsync(admin)).ShouldBeTrue();
        });

        // 3. Web Wizard MUST now be permanently locked out!
        var webLockedEx = await Should.ThrowAsync<BusinessException>(() =>
            wizardAppService.ApplyStepAsync(new ApplySetupStepInputDto
            {
                ConcurrencyStamp = adminRes.ConcurrencyStamp,
                StepId = AdminAccountSetupStepContributor.StepIdentifier,
                Values = new Dictionary<string, string?>
                {
                    ["UserName"] = "attacker",
                    ["Email"] = "attacker@evil.local",
                    ["Password"] = "Attacker#2026",
                    ["ConfirmPassword"] = "Attacker#2026"
                }
            }));
        webLockedEx.Code.ShouldBe(SetupErrorCodes.AlreadyInitializedWebLocked);

        // 4. Start real Local IPC Server (Named Pipe on Windows / Unix Domain Socket on Linux & macOS)
        // and execute gsx-setup CLI commands!
        await using var ipcServer = new SetupIpcServer(
            GetRequiredService<ISetupDataDirectoryResolver>(),
            GetRequiredService<SetupIpcRequestDispatcher>(),
            GetRequiredService<IOptions<SetupOptions>>(),
            new SetupIpcEndpointOptions { WriteEndpointManifest = true },
            GetRequiredService<ILogger<SetupIpcServer>>());

        await ipcServer.StartAsync();

        // 4a. Forged IPC token must be rejected!
        var badOut = new StringWriter();
        var badErr = new StringWriter();
        var badCli = new SetupCliRunner(TextReader.Null, badOut, badErr);
        var badExit = await badCli.ExecuteAsync(new[]
        {
            "status",
            "--ipc-transport", ipcServer.Transport,
            "--ipc-address", ipcServer.Address,
            "--ipc-token", "forged_wrong_token_value",
            "--online-only"
        });
        badExit.ShouldNotBe(0);
        badErr.ToString().ShouldContain("UnauthorizedIpc");

        // 4b. Authenticated host user inspects steps via CLI (auto-discovering App_Data/setup-endpoint.json & setup.ipc.token).
        var stepsOut = new StringWriter();
        var stepsErr = new StringWriter();
        var cli = new SetupCliRunner(TextReader.Null, stepsOut, stepsErr);
        var stepsExit = await cli.ExecuteAsync(new[]
        {
            "steps",
            "--host-dir", TempHostDir,
            "--online-only",
            "--lang", "zh-Hans"
        });
        stepsExit.ShouldBe(0, stepsErr.ToString());
        stepsOut.ToString().ShouldContain("admin-account");
        stepsOut.ToString().ShouldContain("founder_admin");
        stepsOut.ToString().ShouldNotContain("FounderPass#2026");

        // 4c. Host user forgot both admin username and password -> resets both via non-interactive CLI!
        var resetOut = new StringWriter();
        var resetErr = new StringWriter();
        var resetCli = new SetupCliRunner(TextReader.Null, resetOut, resetErr);
        var resetExit = await resetCli.ExecuteAsync(new[]
        {
            "set",
            "--step", "admin-account",
            "--set", "UserName=recovered_admin",
            "--set", "Email=recovered@bambulab.local",
            "--set", "Password=NewRecovered#2026!",
            "--host-dir", TempHostDir,
            "--online-only"
        });
        resetExit.ShouldBe(0, resetErr.ToString());
        resetOut.ToString().ShouldContain("[OK]");

        await WithUnitOfWorkAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<IdentityUserManager>();
            var oldNameLookup = await userManager.FindByNameAsync("founder_admin");
            oldNameLookup.ShouldBeNull();

            var defaultWeakLookup = await userManager.FindByNameAsync("admin");
            defaultWeakLookup.ShouldBeNull();

            var recovered = await userManager.FindByNameAsync("recovered_admin");
            recovered.ShouldNotBeNull();
            recovered.Email.ShouldBe("recovered@bambulab.local");
            (await userManager.CheckPasswordAsync(recovered, "FounderPass#2026")).ShouldBeFalse();
            (await userManager.CheckPasswordAsync(recovered, "NewRecovered#2026!")).ShouldBeTrue();
            (await userManager.IsLockedOutAsync(recovered)).ShouldBeFalse();
            (await userManager.IsInRoleAsync(recovered, "admin")).ShouldBeTrue();
            recovered.SecurityStamp.ShouldNotBe(originalSecurityStamp);
        });

        // 4d. Interactive TUI wizard mode over IPC: select option '2' (admin-account), press Enter to keep
        // username & email, enter a brand-new password, then 'Q' to quit!
        var simulatedTerminalInput = new StringReader(string.Join(Environment.NewLine, new[]
        {
            "2",                   // Select [2] admin-account
            "",                    // Keep current UserName [recovered_admin]
            "",                    // Keep current Email [recovered@bambulab.local]
            "TuiWizardPass#8888",  // Enter new Password
            "Q"                    // Quit interactive menu
        }) + Environment.NewLine);

        var tuiOut = new StringWriter();
        var tuiErr = new StringWriter();
        var tuiCli = new SetupCliRunner(simulatedTerminalInput, tuiOut, tuiErr);
        var tuiExit = await tuiCli.ExecuteAsync(new[]
        {
            "wizard",
            "--host-dir", TempHostDir,
            "--online-only",
            "--lang", "zh-Hans"
        });
        tuiExit.ShouldBe(0, tuiErr.ToString());

        await WithUnitOfWorkAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<IdentityUserManager>();
            var adminAfterTui = await userManager.FindByNameAsync("recovered_admin");
            adminAfterTui.ShouldNotBeNull();
            (await userManager.CheckPasswordAsync(adminAfterTui, "TuiWizardPass#8888")).ShouldBeTrue();
        });

        // Also verify running IDataSeeder on subsequent restarts NEVER re-creates a default 'admin' backdoor user!
        await WithUnitOfWorkAsync(async sp =>
        {
            var seeder = sp.GetRequiredService<IDataSeeder>();
            await seeder.SeedAsync();

            var userManager = sp.GetRequiredService<IdentityUserManager>();
            (await userManager.FindByNameAsync("admin")).ShouldBeNull();
            (await userManager.FindByNameAsync("recovered_admin")).ShouldNotBeNull();
        });
    }

    [Fact]
    public async Task SetupEnforcementMiddleware_Should_Redirect_Before_Init_And_Block_Setup_After_Init()
    {
        var middleware = GetRequiredService<SetupEnforcementMiddleware>();
        var manager = GetRequiredService<SetupManager>();

        // 1. Uninitialized: GET / redirects 302 -> /Setup; GET /api/devices returns 503; GET /Setup passes through.
        var rootCtx = new DefaultHttpContext();
        rootCtx.Request.Method = HttpMethods.Get;
        rootCtx.Request.Path = "/";
        var nextCalled = false;
        await middleware.InvokeAsync(rootCtx, _ => { nextCalled = true; return Task.CompletedTask; });
        nextCalled.ShouldBeFalse();
        rootCtx.Response.StatusCode.ShouldBe(StatusCodes.Status302Found);
        rootCtx.Response.Headers.Location.ToString().ShouldBe("/Setup");

        var apiCtx = new DefaultHttpContext();
        apiCtx.Request.Method = HttpMethods.Get;
        apiCtx.Request.Path = "/api/bambu/devices";
        apiCtx.Response.Body = new MemoryStream();
        await middleware.InvokeAsync(apiCtx, _ => Task.CompletedTask);
        apiCtx.Response.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);

        var setupPageCtx = new DefaultHttpContext();
        setupPageCtx.Request.Method = HttpMethods.Get;
        setupPageCtx.Request.Path = "/Setup";
        var setupPassed = false;
        await middleware.InvokeAsync(setupPageCtx, _ => { setupPassed = true; return Task.CompletedTask; });
        setupPassed.ShouldBeTrue();

        // 2. Complete initialization via LocalCli.
        var st = await manager.GetStatusAsync();
        var r1 = await manager.ApplyStepAsync(
            SetupExecutionChannel.LocalCli,
            DatabaseSetupStepContributor.StepIdentifier,
            st.ConcurrencyStamp,
            new Dictionary<string, string?>
            {
                [DatabaseSetupStepContributor.ProviderFieldKey] = "Sqlite",
                [DatabaseSetupStepContributor.ConnectionStringFieldKey] = $"Data Source={Path.Combine(TempHostDir, "mw.db")}"
            });
        var r2 = await manager.ApplyStepAsync(
            SetupExecutionChannel.LocalCli,
            AdminAccountSetupStepContributor.StepIdentifier,
            r1.ConcurrencyStamp,
            new Dictionary<string, string?>
            {
                ["UserName"] = "mwadmin",
                ["Email"] = "mw@bambulab.local",
                ["Password"] = "MwAdmin#2026"
            },
            completeSetupAfterApply: true);
        r2.IsInitialized.ShouldBeTrue();

        // 3. Initialized: GET / passes through; GET /Setup returns 403; POST /api/setup/wizard/apply-step returns 403.
        var postInitRootCtx = new DefaultHttpContext();
        postInitRootCtx.Request.Method = HttpMethods.Get;
        postInitRootCtx.Request.Path = "/";
        var rootPassed = false;
        await middleware.InvokeAsync(postInitRootCtx, _ => { rootPassed = true; return Task.CompletedTask; });
        rootPassed.ShouldBeTrue();

        var lockedSetupCtx = new DefaultHttpContext();
        lockedSetupCtx.Request.Method = HttpMethods.Get;
        lockedSetupCtx.Request.Path = "/Setup";
        lockedSetupCtx.Response.Body = new MemoryStream();
        var lockedNext = false;
        await middleware.InvokeAsync(lockedSetupCtx, _ => { lockedNext = true; return Task.CompletedTask; });
        lockedNext.ShouldBeFalse();
        lockedSetupCtx.Response.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);

        var lockedApiCtx = new DefaultHttpContext();
        lockedApiCtx.Request.Method = HttpMethods.Post;
        lockedApiCtx.Request.Path = "/api/setup/wizard/apply-step";
        lockedApiCtx.Response.Body = new MemoryStream();
        await middleware.InvokeAsync(lockedApiCtx, _ => Task.CompletedTask);
        lockedApiCtx.Response.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task FileBackedSqlite_SetupAndLogin_WithNestedSecurityLogWrite_ShouldNotLockDatabase()
    {
        var hostDir = Path.Combine(Path.GetTempPath(), $"gsx-sqlite-login-lock-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(hostDir);
        var dbFilePath = Path.Combine(hostDir, "BambuLabPrinter_Unified.db");

        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "Sqlite",
                    ["ConnectionStrings:Default"] = $"Data Source={dbFilePath}"
                })
                .Build();

            using var app = await AbpApplicationFactory.CreateAsync<FileBackedSqliteHostSimulationTestModule>(options =>
            {
                options.Services.ReplaceConfiguration(configuration);
                options.UseAutofac();
                options.Services.Configure<SetupOptions>(opts =>
                {
                    opts.ContentRootPath = hostDir;
                    opts.EnableIpcServer = false;
                });
                options.Services.Configure<BambuLabPrinterSetupOptions>(opts =>
                {
                    opts.UseDbContext<BridgeIntegrationTestDbContext>(dbOpts => new BridgeIntegrationTestDbContext(dbOpts));
                });
            });

            await app.InitializeAsync();

            var wizard = app.ServiceProvider.GetRequiredService<ISetupWizardAppService>();
            var schema = await wizard.GetSchemaAsync();

            var dbStep = await wizard.ApplyStepAsync(new ApplySetupStepInputDto
            {
                ConcurrencyStamp = schema.Status.ConcurrencyStamp,
                StepId = DatabaseSetupStepContributor.StepIdentifier,
                Values = new Dictionary<string, string?>
                {
                    [DatabaseSetupStepContributor.ProviderFieldKey] = "Sqlite",
                    [DatabaseSetupStepContributor.ConnectionStringFieldKey] = $"Data Source={dbFilePath}"
                }
            });
            dbStep.Succeeded.ShouldBeTrue(dbStep.Message);

            var adminStep = await wizard.ApplyStepAsync(new ApplySetupStepInputDto
            {
                ConcurrencyStamp = dbStep.ConcurrencyStamp,
                StepId = AdminAccountSetupStepContributor.StepIdentifier,
                Values = new Dictionary<string, string?>
                {
                    ["UserName"] = "admin",
                    ["Email"] = "admin@bambulab.local",
                    ["Password"] = "AdminPass#2026",
                    ["ConfirmPassword"] = "AdminPass#2026"
                },
                CompleteSetupAfterApply = true
            });
            adminStep.Succeeded.ShouldBeTrue(adminStep.Message);

            // Simulate LoginModel.OnPostAsync: an outer POST transactional UOW modifies IdentityUser,
            // and BEFORE the outer UOW completes, IdentitySecurityLogManager.SaveAsync executes a nested
            // requiresNew UOW inserting into AbpSecurityLogs on the same file-backed SQLite database.
            using (var loginScope = app.ServiceProvider.CreateScope())
            {
                var uowManager = loginScope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
                using var outerPostUow = uowManager.Begin(new AbpUnitOfWorkOptions { IsTransactional = true });

                var userManager = loginScope.ServiceProvider.GetRequiredService<IdentityUserManager>();
                var securityLogManager = loginScope.ServiceProvider.GetRequiredService<IdentitySecurityLogManager>();

                var admin = await userManager.FindByNameAsync("admin");
                admin.ShouldNotBeNull();
                (await userManager.CheckPasswordAsync(admin, "AdminPass#2026")).ShouldBeTrue();

                // Trigger an outer write on IdentityDbContext (mirroring SignInManager updating user state).
                await userManager.UpdateSecurityStampAsync(admin);
                await outerPostUow.SaveChangesAsync();

                // Trigger nested requiresNew write to AbpSecurityLogs while outer UOW is still active.
                await securityLogManager.SaveAsync(new IdentitySecurityLogContext
                {
                    Identity = IdentitySecurityLogIdentityConsts.Identity,
                    Action = IdentitySecurityLogActionConsts.LoginSucceeded,
                    UserName = admin.UserName
                });

                await outerPostUow.CompleteAsync();
            }

            // Verify AbpSecurityLogs row was persisted cleanly without SQLite Error 5.
            var securityLogRepo = app.ServiceProvider.GetRequiredService<IIdentitySecurityLogRepository>();
            using (var verifyScope = app.ServiceProvider.CreateScope())
            {
                var uowManager = verifyScope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
                using var verifyUow = uowManager.Begin();
                var logs = await securityLogRepo.GetListAsync();
                logs.ShouldContain(l => l.UserName == "admin" && l.Action == IdentitySecurityLogActionConsts.LoginSucceeded);
                await verifyUow.CompleteAsync();
            }

            await app.ShutdownAsync();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try
            {
                if (Directory.Exists(hostDir))
                {
                    Directory.Delete(hostDir, recursive: true);
                }
            }
            catch
            {
                // Ignore temp cleanup race.
            }
        }
    }

    private async Task WithUnitOfWorkAsync(Func<IServiceProvider, Task> action)
    {
        using var scope = ServiceProvider.CreateScope();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        using var uow = uowManager.Begin();
        await action(scope.ServiceProvider);
        await uow.CompleteAsync();
    }

    public override void Dispose()
    {
        base.Dispose();
        _inMemoryConnection?.Dispose();
        try
        {
            if (_tempHostDir != null && Directory.Exists(_tempHostDir))
            {
                Directory.Delete(_tempHostDir, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup race.
        }
    }
}
