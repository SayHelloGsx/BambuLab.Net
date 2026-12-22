using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Setup.Database;
using Gsx.BambuLabPrinter.Setup.Localization;
using Gsx.Setup;
using Gsx.Setup.Contributors;
using Gsx.Setup.Protocol;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter.Setup.Contributors;

public class DatabaseSetupStepContributor : ISetupStepContributor, ITransientDependency
{
    public const string StepIdentifier = "database";
    public const string ProviderFieldKey = "Provider";
    public const string ConnectionStringFieldKey = "ConnectionString";
    public const string SetupConfigFileName = "appsettings.setup.json";

    private readonly IEnumerable<ISetupDatabaseProvider> _providers;
    private readonly ISetupDataDirectoryResolver _directoryResolver;
    private readonly IConfiguration _configuration;
    private readonly ISetupRuntimeDiagnostics _diagnostics;
    private readonly IStringLocalizer<BambuLabPrinterSetupResource> _localizer;
    private readonly BambuLabPrinterSetupOptions _bridgeOptions;

    public DatabaseSetupStepContributor(
        IEnumerable<ISetupDatabaseProvider> providers,
        ISetupDataDirectoryResolver directoryResolver,
        IConfiguration configuration,
        ISetupRuntimeDiagnostics diagnostics,
        IStringLocalizer<BambuLabPrinterSetupResource> localizer,
        IOptions<BambuLabPrinterSetupOptions> bridgeOptions)
    {
        _providers = providers;
        _directoryResolver = directoryResolver;
        _configuration = configuration;
        _diagnostics = diagnostics;
        _localizer = localizer;
        _bridgeOptions = bridgeOptions.Value;
    }

    public virtual string StepId => StepIdentifier;

    public virtual int Order => 100;

    public virtual bool IsRequired => true;

    public virtual bool AllowWebSetup => true;

    public virtual bool AllowCliReconfigure => true;

    public virtual async Task<SetupStepDescriptorModel> DescribeAsync(
        SetupDescribeContext context,
        CancellationToken cancellationToken = default)
    {
        var (currentProvider, currentConnStr) = await ReadEffectiveConfigAsync(cancellationToken);
        var maskedConnStr = SetupIpcFraming.MaskConnectionStringSecrets(currentConnStr);

        var availableProviders = GetAvailableProviders();
        var options = availableProviders
            .Select(p => new SetupFieldOptionModel
            {
                Value = p.Name,
                Label = p.GetDisplayName(_localizer),
                Description = p.DefaultConnectionStringExample
            })
            .ToList();

        return new SetupStepDescriptorModel
        {
            StepId = StepId,
            Order = Order,
            Title = _localizer["Step:Database:Title"].Value,
            Description = _localizer["Step:Database:Description"].Value,
            IsRequired = IsRequired,
            Fields = new List<SetupFieldDescriptorModel>
            {
                new()
                {
                    Key = ProviderFieldKey,
                    DisplayName = _localizer["Field:DbProvider"].Value,
                    Description = _localizer["Field:DbProviderDesc"].Value,
                    InputType = SetupFieldInputType.Select,
                    IsRequired = true,
                    CurrentValue = currentProvider,
                    DefaultValue = SqliteSetupDatabaseProvider.ProviderName,
                    Options = options
                },
                new()
                {
                    Key = ConnectionStringFieldKey,
                    DisplayName = _localizer["Field:ConnectionString"].Value,
                    Description = _localizer["Field:ConnectionStringDesc"].Value,
                    Placeholder = availableProviders.FirstOrDefault(p =>
                        string.Equals(p.Name, currentProvider, StringComparison.OrdinalIgnoreCase))?.DefaultConnectionStringExample
                        ?? "App_Data/BambuLabPrinter_Unified.db",
                    InputType = SetupFieldInputType.Text,
                    IsRequired = true,
                    CurrentValue = maskedConnStr,
                    DefaultValue = "Data Source=App_Data/BambuLabPrinter_Unified.db",
                    MaxLength = 2048
                }
            }
        };
    }

    public virtual async Task<SetupValidationResultModel> ValidateAndTestAsync(
        SetupExecutionContext context,
        CancellationToken cancellationToken = default)
    {
        var providerName = context.GetString(ProviderFieldKey) ?? SqliteSetupDatabaseProvider.ProviderName;
        var provider = ResolveProvider(providerName);
        if (provider == null || !provider.IsDriverAvailable)
        {
            return SetupValidationResultModel.FieldError(
                ProviderFieldKey,
                _localizer["Database:ProviderUnavailable", providerName].Value,
                "ProviderUnavailable");
        }

        var rawInputConn = context.GetString(ConnectionStringFieldKey);
        var effectiveConn = await UnmaskIfUnchangedAsync(rawInputConn, cancellationToken);
        if (string.IsNullOrWhiteSpace(effectiveConn))
        {
            return SetupValidationResultModel.FieldError(
                ConnectionStringFieldKey,
                context.DefaultLocalizer["Validation:FieldRequired", _localizer["Field:ConnectionString"].Value].Value,
                "Required");
        }

        try
        {
            await provider.TestConnectionAsync(
                effectiveConn,
                _directoryResolver.GetContentRootDirectory(),
                cancellationToken);

            return SetupValidationResultModel.Success(
                _localizer["Database:TestSuccess", provider.GetDisplayName(_localizer)].Value);
        }
        catch (Exception ex)
        {
            return SetupValidationResultModel.FieldError(
                ConnectionStringFieldKey,
                _localizer["Database:TestFailed", ex.Message].Value,
                "ConnectionFailed");
        }
    }

    public virtual async Task<SetupContributorApplyResult> ApplyAsync(
        SetupExecutionContext context,
        CancellationToken cancellationToken = default)
    {
        var providerName = context.GetRequiredString(ProviderFieldKey);
        var provider = ResolveProvider(providerName);
        if (provider == null || !provider.IsDriverAvailable)
        {
            return SetupContributorApplyResult.Failure(
                _localizer["Database:ProviderUnavailable", providerName].Value);
        }

        var rawInputConn = context.GetRequiredString(ConnectionStringFieldKey);
        var effectiveConn = await UnmaskIfUnchangedAsync(rawInputConn, cancellationToken);
        var contentRoot = _directoryResolver.GetContentRootDirectory();

        if (string.Equals(provider.Name, SqliteSetupDatabaseProvider.ProviderName, StringComparison.OrdinalIgnoreCase))
        {
            effectiveConn = SqliteSetupDatabaseProvider.NormalizeSqliteConnectionString(
                effectiveConn,
                contentRoot,
                ensureDirectory: true);
        }

        try
        {
            await provider.TestConnectionAsync(effectiveConn, contentRoot, cancellationToken);

            if (_bridgeOptions.DbContextFactory != null)
            {
                var builder = _bridgeOptions.DbContextOptionsBuilderFactory();
                var migrationsAssembly = _bridgeOptions.GetMigrationsAssemblyOrNull(provider.Name);
                provider.ConfigureDbContextBuilder(builder, effectiveConn, migrationsAssembly);
                await using var dbContext = _bridgeOptions.DbContextFactory(builder.Options);
                await provider.InitializeSchemaAsync(dbContext, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            return SetupContributorApplyResult.Failure(
                _localizer["Database:TestFailed", ex.Message].Value,
                new[]
                {
                    new SetupValidationIssueModel
                    {
                        FieldKey = ConnectionStringFieldKey,
                        Code = "SchemaInitFailed",
                        Message = _localizer["Database:TestFailed", ex.Message].Value
                    }
                });
        }

        var activeRuntimeProvider = _configuration[SetupDatabaseProviderHelper.ProviderConfigKey]
            ?? SqliteSetupDatabaseProvider.ProviderName;
        var rawActiveRuntimeConn = _configuration.GetConnectionString(_bridgeOptions.ConnectionStringName) ?? string.Empty;

        await WriteSetupSettingsJsonAsync(provider.Name, effectiveConn, cancellationToken);

        // Compare directly against raw active runtime connection string so that normalizing a relative
        // SQLite path to an absolute path also reloads the host and unifies all pooled connections.
        var configChanged =
            !string.Equals(activeRuntimeProvider, provider.Name, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(rawActiveRuntimeConn, effectiveConn, StringComparison.Ordinal);

        var requiresReload = _bridgeOptions.EnableHotReloadOnDatabaseChange &&
                             (configChanged || _diagnostics.IsDegradedSafeMode);

        if (!requiresReload && _diagnostics.IsDegradedSafeMode)
        {
            _diagnostics.ClearSafeMode();
        }

        var msg = requiresReload
            ? _localizer["Database:AppliedWithReload"].Value
            : _localizer["Database:AppliedNoReload"].Value;

        return SetupContributorApplyResult.Success(msg, requiresReload);
    }

    private List<ISetupDatabaseProvider> GetAvailableProviders()
    {
        return _providers
            .Where(p => p.IsDriverAvailable)
            .OrderBy(p => p.Order)
            .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private ISetupDatabaseProvider? ResolveProvider(string name)
    {
        return _providers.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<string> UnmaskIfUnchangedAsync(string? submitted, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(submitted))
        {
            return string.Empty;
        }

        var (_, existingRaw) = await ReadEffectiveConfigAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(existingRaw))
        {
            var existingMasked = SetupIpcFraming.MaskConnectionStringSecrets(existingRaw);
            if (string.Equals(submitted, existingMasked, StringComparison.Ordinal))
            {
                return existingRaw;
            }
        }

        return submitted;
    }

    private async Task<(string Provider, string ConnectionString)> ReadEffectiveConfigAsync(
        CancellationToken cancellationToken)
    {
        var setupJsonPath = Path.Combine(_directoryResolver.GetDataDirectory(), SetupConfigFileName);
        if (File.Exists(setupJsonPath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(setupJsonPath, cancellationToken);
                var node = JsonNode.Parse(json);
                var savedProvider = node?["Database"]?["Provider"]?.GetValue<string>();
                var savedConn = node?["ConnectionStrings"]?[_bridgeOptions.ConnectionStringName]?.GetValue<string>();
                if (!string.IsNullOrWhiteSpace(savedProvider) || !string.IsNullOrWhiteSpace(savedConn))
                {
                    return (
                        savedProvider ?? SqliteSetupDatabaseProvider.ProviderName,
                        savedConn ?? string.Empty);
                }
            }
            catch
            {
                // Fall back to IConfiguration if JSON file cannot be parsed.
            }
        }

        var cfgProvider = _configuration[SetupDatabaseProviderHelper.ProviderConfigKey]
            ?? SqliteSetupDatabaseProvider.ProviderName;
        var cfgConn = _configuration.GetConnectionString(_bridgeOptions.ConnectionStringName)
            ?? "Data Source=App_Data/BambuLabPrinter_Unified.db";

        return (cfgProvider, cfgConn);
    }

    private async Task WriteSetupSettingsJsonAsync(
        string providerName,
        string connectionString,
        CancellationToken cancellationToken)
    {
        var dataDir = _directoryResolver.EnsureDataDirectoryExists();
        var targetPath = Path.Combine(dataDir, SetupConfigFileName);
        JsonObject rootObj;

        if (File.Exists(targetPath))
        {
            try
            {
                var existing = await File.ReadAllTextAsync(targetPath, cancellationToken);
                rootObj = JsonNode.Parse(existing) as JsonObject ?? new JsonObject();
            }
            catch
            {
                rootObj = new JsonObject();
            }
        }
        else
        {
            rootObj = new JsonObject();
        }

        var dbObj = rootObj["Database"] as JsonObject ?? new JsonObject();
        dbObj["Provider"] = providerName;
        rootObj["Database"] = dbObj;

        var csObj = rootObj["ConnectionStrings"] as JsonObject ?? new JsonObject();
        csObj[_bridgeOptions.ConnectionStringName] = connectionString;
        rootObj["ConnectionStrings"] = csObj;

        var tempPath = Path.Combine(dataDir, $"{SetupConfigFileName}.{Guid.NewGuid():N}.tmp");
        var formatted = rootObj.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(tempPath, formatted, cancellationToken);

        if (!OperatingSystem.IsWindows())
        {
            try
            {
                File.SetUnixFileMode(tempPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch
            {
                // Ignore filesystems without POSIX chmod.
            }
        }

        File.Move(tempPath, targetPath, overwrite: true);
    }
}
