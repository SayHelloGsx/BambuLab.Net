using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;

namespace Gsx.Setup.Cli;

public sealed class SetupCliRunner
{
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly Func<SetupCliConnectionOptions, CancellationToken, Task<ISetupIpcSession>> _sessionFactory;

    public SetupCliRunner(
        TextReader? input = null,
        TextWriter? output = null,
        TextWriter? error = null,
        Func<SetupCliConnectionOptions, CancellationToken, Task<ISetupIpcSession>>? sessionFactory = null)
    {
        _input = input ?? Console.In;
        _output = output ?? Console.Out;
        _error = error ?? Console.Error;
        _sessionFactory = sessionFactory ?? (async (opts, ct) => await SetupIpcClientSession.ConnectAsync(opts, ct));
    }

    public async Task<int> ExecuteAsync(string[] args, CancellationToken cancellationToken = default)
    {
        var parsed = ParsedArgs.Parse(args);
        if (parsed.ShowHelp)
        {
            WriteHelp();
            return 0;
        }

        var connOptions = new SetupCliConnectionOptions
        {
            HostDirectory = parsed.HostDirectory,
            HostAssemblyPath = parsed.HostAssemblyPath,
            ExplicitTransport = parsed.Transport,
            ExplicitAddress = parsed.Address,
            ExplicitAuthToken = parsed.AuthToken,
            Culture = parsed.Language ?? DetectDefaultCulture(),
            AllowOfflineFallback = !parsed.OnlineOnly
        };

        ISetupIpcSession session;
        try
        {
            session = await _sessionFactory(connOptions, cancellationToken);
        }
        catch (Exception ex)
        {
            await WriteFailureAsync(parsed.JsonOutput, "Setup:ConnectionFailed", ex.Message);
            return 2;
        }

        await using (session)
        {
            try
            {
                return parsed.Command switch
                {
                    "status" => await RunStatusAsync(session, parsed, cancellationToken),
                    "steps" or "list" => await RunStepsAsync(session, parsed, cancellationToken),
                    "get" or "show" => await RunGetAsync(session, parsed, cancellationToken),
                    "test" or "validate" => await RunTestAsync(session, parsed, cancellationToken),
                    "set" => await RunSetAsync(session, parsed, cancellationToken),
                    "apply" => await RunApplyFileAsync(session, parsed, cancellationToken),
                    "complete" => await RunCompleteAsync(session, parsed, cancellationToken),
                    "reload" => await RunReloadAsync(session, parsed, cancellationToken),
                    "wizard" or "ui" or "" => await RunInteractiveWizardAsync(session, parsed, cancellationToken),
                    _ => await UnknownCommandAsync(parsed.Command)
                };
            }
            catch (OperationCanceledException)
            {
                await _error.WriteLineAsync("Cancelled.");
                return 130;
            }
            catch (Exception ex)
            {
                await WriteFailureAsync(parsed.JsonOutput, "Setup:CliError", ex.Message);
                return 1;
            }
        }
    }

    private async Task<int> RunStatusAsync(
        ISetupIpcSession session,
        ParsedArgs parsed,
        CancellationToken cancellationToken)
    {
        var resp = await session.SendAsync(new SetupIpcRequest
        {
            Command = SetupIpcCommandNames.GetStatus
        }, cancellationToken);

        if (!resp.Succeeded || resp.Status == null)
        {
            await WriteFailureAsync(parsed.JsonOutput, resp.ErrorCode, resp.ErrorMessage);
            return 1;
        }

        if (parsed.JsonOutput)
        {
            await _output.WriteLineAsync(JsonSerializer.Serialize(resp.Status, SetupJsonSerializer.IndentedOptions));
            return 0;
        }

        var isZh = IsChinese(parsed.Language);
        var s = resp.Status;
        await _output.WriteLineAsync("==================================================");
        await _output.WriteLineAsync(isZh
            ? $"  系统初始化状态 ({s.ApplicationName ?? "ABP Host"})"
            : $"  System Setup Status ({s.ApplicationName ?? "ABP Host"})");
        await _output.WriteLineAsync("==================================================");
        await _output.WriteLineAsync(isZh
            ? $"  连接模式     : {(session.IsOfflineHeadless ? "离线无头修复模式 (Headless)" : $"在线本地 IPC (PID {s.HostProcessId})")}"
            : $"  Mode         : {(session.IsOfflineHeadless ? "Offline Headless" : $"Online Local IPC (PID {s.HostProcessId})")}");
        await _output.WriteLineAsync(isZh
            ? $"  是否已初始化 : {(s.IsInitialized ? "是 (Web 引导已安全锁定)" : "否 (等待首次初始化)")}"
            : $"  Initialized  : {(s.IsInitialized ? "Yes (Web Wizard Locked)" : "No (Pending Setup)")}");
        if (s.InitializedAtUtc.HasValue)
        {
            await _output.WriteLineAsync(isZh
                ? $"  初始化时间   : {s.InitializedAtUtc.Value:yyyy-MM-dd HH:mm:ss} UTC"
                : $"  InitializedAt: {s.InitializedAtUtc.Value:yyyy-MM-dd HH:mm:ss} UTC");
        }
        if (s.IsDegradedSafeMode)
        {
            await _output.WriteLineAsync(isZh
                ? $"  [!] 安全模式 : 是 — {s.SafeModeReason}"
                : $"  [!] SafeMode : Yes — {s.SafeModeReason}");
        }
        await _output.WriteLineAsync($"  Stamp        : {s.ConcurrencyStamp}");
        return 0;
    }

    private async Task<int> RunStepsAsync(
        ISetupIpcSession session,
        ParsedArgs parsed,
        CancellationToken cancellationToken)
    {
        var resp = await session.SendAsync(new SetupIpcRequest
        {
            Command = SetupIpcCommandNames.GetSchema
        }, cancellationToken);

        if (!resp.Succeeded || resp.Schema == null)
        {
            await WriteFailureAsync(parsed.JsonOutput, resp.ErrorCode, resp.ErrorMessage);
            return 1;
        }

        if (parsed.JsonOutput)
        {
            await _output.WriteLineAsync(JsonSerializer.Serialize(resp.Schema, SetupJsonSerializer.IndentedOptions));
            return 0;
        }

        var isZh = IsChinese(parsed.Language);
        foreach (var step in resp.Schema.Steps)
        {
            var statusTag = step.IsCompleted ? (isZh ? "[已完成]" : "[Done]") : (isZh ? "[待配置]" : "[Pending]");
            await _output.WriteLineAsync($"{statusTag} {step.StepId} (Order={step.Order}) - {step.Title}");
            if (!string.IsNullOrWhiteSpace(step.Description))
            {
                await _output.WriteLineAsync($"    {step.Description}");
            }
            foreach (var f in step.Fields)
            {
                var req = f.IsRequired ? "*" : " ";
                var valPreview = f.IsSecret
                    ? (f.HasExistingValue ? "****** (configured)" : "(unset)")
                    : (f.CurrentValue ?? f.DefaultValue ?? "(empty)");
                await _output.WriteLineAsync($"    {req} {f.Key} [{f.InputType}] ({f.DisplayName}) = {valPreview}");
                if (f.Options.Count > 0)
                {
                    var opts = string.Join(" | ", f.Options.Select(o => $"{o.Value}({o.Label})"));
                    await _output.WriteLineAsync($"        Options: {opts}");
                }
            }
            await _output.WriteLineAsync();
        }

        return 0;
    }

    private async Task<int> RunGetAsync(
        ISetupIpcSession session,
        ParsedArgs parsed,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(parsed.StepId))
        {
            await WriteFailureAsync(parsed.JsonOutput, "Setup:MissingArgument", "--step <stepId> is required.");
            return 1;
        }

        var resp = await session.SendAsync(new SetupIpcRequest
        {
            Command = SetupIpcCommandNames.GetSchema
        }, cancellationToken);

        if (!resp.Succeeded || resp.Schema == null)
        {
            await WriteFailureAsync(parsed.JsonOutput, resp.ErrorCode, resp.ErrorMessage);
            return 1;
        }

        var step = resp.Schema.Steps.FirstOrDefault(
            s => string.Equals(s.StepId, parsed.StepId, StringComparison.OrdinalIgnoreCase));

        if (step == null)
        {
            await WriteFailureAsync(parsed.JsonOutput, "Setup:010002", $"Step '{parsed.StepId}' was not found.");
            return 1;
        }

        if (!string.IsNullOrWhiteSpace(parsed.FieldKey))
        {
            var field = step.Fields.FirstOrDefault(
                f => string.Equals(f.Key, parsed.FieldKey, StringComparison.OrdinalIgnoreCase));
            if (field == null)
            {
                await WriteFailureAsync(parsed.JsonOutput, "Setup:FieldNotFound", $"Field '{parsed.FieldKey}' was not found in step '{step.StepId}'.");
                return 1;
            }

            if (parsed.JsonOutput)
            {
                await _output.WriteLineAsync(JsonSerializer.Serialize(field, SetupJsonSerializer.IndentedOptions));
            }
            else
            {
                await _output.WriteLineAsync(field.IsSecret
                    ? (field.HasExistingValue ? "******" : string.Empty)
                    : (field.CurrentValue ?? field.DefaultValue ?? string.Empty));
            }
            return 0;
        }

        if (parsed.JsonOutput)
        {
            await _output.WriteLineAsync(JsonSerializer.Serialize(step, SetupJsonSerializer.IndentedOptions));
            return 0;
        }

        await _output.WriteLineAsync($"{step.StepId} - {step.Title}");
        foreach (var f in step.Fields)
        {
            var val = f.IsSecret
                ? (f.HasExistingValue ? "******" : "(unset)")
                : (f.CurrentValue ?? f.DefaultValue ?? string.Empty);
            await _output.WriteLineAsync($"  {f.Key} = {val}");
        }
        return 0;
    }

    private async Task<int> RunTestAsync(
        ISetupIpcSession session,
        ParsedArgs parsed,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(parsed.StepId))
        {
            await WriteFailureAsync(parsed.JsonOutput, "Setup:MissingArgument", "--step <stepId> is required.");
            return 1;
        }

        var resp = await session.SendAsync(new SetupIpcRequest
        {
            Command = SetupIpcCommandNames.ValidateStep,
            StepId = parsed.StepId,
            Values = parsed.KeyValues
        }, cancellationToken);

        if (parsed.JsonOutput && resp.ValidationResult != null)
        {
            await _output.WriteLineAsync(JsonSerializer.Serialize(resp.ValidationResult, SetupJsonSerializer.IndentedOptions));
            return resp.Succeeded ? 0 : 1;
        }

        if (!resp.Succeeded)
        {
            await WriteValidationIssuesAsync(resp.ErrorMessage, resp.ValidationResult?.Issues);
            return 1;
        }

        await _output.WriteLineAsync($"[OK] {resp.ValidationResult?.SummaryMessage ?? "Validation passed."}");
        return 0;
    }

    private async Task<int> RunSetAsync(
        ISetupIpcSession session,
        ParsedArgs parsed,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(parsed.StepId))
        {
            await WriteFailureAsync(parsed.JsonOutput, "Setup:MissingArgument", "--step <stepId> is required.");
            return 1;
        }

        var resp = await session.SendAsync(new SetupIpcRequest
        {
            Command = SetupIpcCommandNames.ApplyStep,
            StepId = parsed.StepId,
            ConcurrencyStamp = parsed.ConcurrencyStamp,
            Values = parsed.KeyValues,
            CompleteAfterApply = parsed.CompleteSetup
        }, cancellationToken);

        if (!resp.Succeeded || resp.ExecutionResult == null)
        {
            if (parsed.JsonOutput && resp.ExecutionResult != null)
            {
                await _output.WriteLineAsync(JsonSerializer.Serialize(resp.ExecutionResult, SetupJsonSerializer.IndentedOptions));
            }
            else
            {
                await WriteValidationIssuesAsync(resp.ErrorMessage ?? resp.ExecutionResult?.Message, resp.ExecutionResult?.Issues);
            }
            return 1;
        }

        if (resp.ExecutionResult.RequiresHostReload && !parsed.NoWaitReload && !session.IsOfflineHeadless)
        {
            if (!parsed.JsonOutput)
            {
                await _output.WriteLineAsync(IsChinese(parsed.Language)
                    ? "配置已写入，正在等待宿主进程平滑重载服务容器..."
                    : "Configuration saved. Waiting for in-process host reload...");
            }
            await session.WaitForReloadAsync(cancellationToken);
        }

        if (parsed.JsonOutput)
        {
            await _output.WriteLineAsync(JsonSerializer.Serialize(resp.ExecutionResult, SetupJsonSerializer.IndentedOptions));
            return 0;
        }

        await _output.WriteLineAsync($"[OK] {resp.ExecutionResult.StepId}: {resp.ExecutionResult.Message ?? "Applied successfully."}");
        return 0;
    }

    private async Task<int> RunApplyFileAsync(
        ISetupIpcSession session,
        ParsedArgs parsed,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(parsed.FilePath) || !File.Exists(parsed.FilePath))
        {
            await WriteFailureAsync(parsed.JsonOutput, "Setup:FileNotFound", $"Configuration file '{parsed.FilePath}' was not found.");
            return 1;
        }

        var content = await File.ReadAllTextAsync(parsed.FilePath, cancellationToken);
        var batch = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string?>>>(
            content,
            SetupJsonSerializer.Options);

        if (batch == null || batch.Count == 0)
        {
            await WriteFailureAsync(parsed.JsonOutput, "Setup:EmptyBatch", "No steps found in JSON file.");
            return 1;
        }

        foreach (var (stepId, values) in batch)
        {
            var resp = await session.SendAsync(new SetupIpcRequest
            {
                Command = SetupIpcCommandNames.ApplyStep,
                StepId = stepId,
                Values = values
            }, cancellationToken);

            if (!resp.Succeeded || resp.ExecutionResult == null)
            {
                await WriteValidationIssuesAsync(resp.ErrorMessage ?? resp.ExecutionResult?.Message, resp.ExecutionResult?.Issues);
                return 1;
            }

            if (!parsed.JsonOutput)
            {
                await _output.WriteLineAsync($"[OK] {stepId}: {resp.ExecutionResult.Message ?? "Applied."}");
            }

            if (resp.ExecutionResult.RequiresHostReload)
            {
                await session.WaitForReloadAsync(cancellationToken);
            }
        }

        if (parsed.CompleteSetup)
        {
            return await RunCompleteAsync(session, parsed, cancellationToken);
        }

        return 0;
    }

    private async Task<int> RunCompleteAsync(
        ISetupIpcSession session,
        ParsedArgs parsed,
        CancellationToken cancellationToken)
    {
        var resp = await session.SendAsync(new SetupIpcRequest
        {
            Command = SetupIpcCommandNames.CompleteSetup,
            ConcurrencyStamp = parsed.ConcurrencyStamp
        }, cancellationToken);

        if (!resp.Succeeded || resp.Status == null)
        {
            await WriteFailureAsync(parsed.JsonOutput, resp.ErrorCode, resp.ErrorMessage);
            return 1;
        }

        if (parsed.JsonOutput)
        {
            await _output.WriteLineAsync(JsonSerializer.Serialize(resp.Status, SetupJsonSerializer.IndentedOptions));
            return 0;
        }

        await _output.WriteLineAsync(IsChinese(parsed.Language)
            ? "[OK] 系统初始化已完成，Web 引导入口现已永久锁定。"
            : "[OK] System initialization completed. Web setup wizard is now locked.");
        return 0;
    }

    private async Task<int> RunReloadAsync(
        ISetupIpcSession session,
        ParsedArgs parsed,
        CancellationToken cancellationToken)
    {
        var resp = await session.SendAsync(new SetupIpcRequest
        {
            Command = SetupIpcCommandNames.ReloadHost
        }, cancellationToken);

        if (!resp.Succeeded)
        {
            await WriteFailureAsync(parsed.JsonOutput, resp.ErrorCode, resp.ErrorMessage);
            return 1;
        }

        if (!session.IsOfflineHeadless && !parsed.NoWaitReload)
        {
            await session.WaitForReloadAsync(cancellationToken);
        }

        await _output.WriteLineAsync("[OK] Host reloaded.");
        return 0;
    }

    private async Task<int> RunInteractiveWizardAsync(
        ISetupIpcSession session,
        ParsedArgs parsed,
        CancellationToken cancellationToken)
    {
        var isZh = IsChinese(parsed.Language);

        while (!cancellationToken.IsCancellationRequested)
        {
            var schemaResp = await session.SendAsync(new SetupIpcRequest
            {
                Command = SetupIpcCommandNames.GetSchema
            }, cancellationToken);

            if (!schemaResp.Succeeded || schemaResp.Schema == null)
            {
                await WriteFailureAsync(false, schemaResp.ErrorCode, schemaResp.ErrorMessage);
                return 1;
            }

            var snapshot = schemaResp.Schema;
            await _output.WriteLineAsync();
            await _output.WriteLineAsync("╔══════════════════════════════════════════════════════════════╗");
            await _output.WriteLineAsync(isZh
                ? $"║  gsx-setup 宿主机初始化与维护终端 ({snapshot.Status.ApplicationName ?? "ABP System"})"
                : $"║  gsx-setup Host Initialization & Maintenance CLI ({snapshot.Status.ApplicationName ?? "ABP System"})");
            await _output.WriteLineAsync("╚══════════════════════════════════════════════════════════════╝");
            await _output.WriteLineAsync(isZh
                ? $"  当前模式: {(session.IsOfflineHeadless ? "离线无头修复模式 (Host 未启动)" : $"在线进程间通信 (PID: {snapshot.Status.HostProcessId})")}"
                : $"  Channel : {(session.IsOfflineHeadless ? "Offline Headless Mode" : $"Online Local IPC (PID: {snapshot.Status.HostProcessId})")}");
            await _output.WriteLineAsync(isZh
                ? $"  系统状态: {(snapshot.Status.IsInitialized ? "已初始化 (Web 引导已关闭，CLI 可随时修改/重置字段)" : "未初始化")}"
                : $"  Status  : {(snapshot.Status.IsInitialized ? "Initialized (Web locked; CLI reconfiguration active)" : "Uninitialized")}");

            if (snapshot.Status.IsDegradedSafeMode)
            {
                await _output.WriteLineAsync(isZh
                    ? $"  [警告] 数据库/启动处于安全模式: {snapshot.Status.SafeModeReason}"
                    : $"  [WARN] Host is in Safe Mode: {snapshot.Status.SafeModeReason}");
            }

            await _output.WriteLineAsync();
            var menuItems = new List<(string Key, string Label, Func<Task<bool>> Action)>();

            if (!snapshot.Status.IsInitialized && snapshot.Steps.Count > 0)
            {
                menuItems.Add(("A", isZh ? "运行完整首次初始化向导（按顺序完成全部步骤）" : "Run full initialization wizard (all steps)", async () =>
                {
                    await ExecuteInteractiveStepSequenceAsync(session, snapshot.Steps.Select(s => s.StepId).ToList(), completeAtEnd: true, isZh, cancellationToken);
                    return false;
                }));
            }

            for (var i = 0; i < snapshot.Steps.Count; i++)
            {
                var step = snapshot.Steps[i];
                var badge = step.IsCompleted ? "✓" : "•";
                var label = isZh
                    ? $"[{badge}] 修改/重置：{step.Title} ({step.StepId})"
                    : $"[{badge}] Configure/Reset: {step.Title} ({step.StepId})";

                menuItems.Add(((i + 1).ToString(CultureInfo.InvariantCulture), label, async () =>
                {
                    await ExecuteInteractiveSingleStepAsync(session, step.StepId, completeAfter: false, isZh, cancellationToken);
                    return false;
                }));
            }

            if (!snapshot.Status.IsInitialized && snapshot.Steps.Where(s => s.IsRequired).All(s => s.IsCompleted))
            {
                menuItems.Add(("C", isZh ? "确认完成初始化并永久锁定 Web 引导页" : "Mark initialization complete & lock Web wizard", async () =>
                {
                    await RunCompleteAsync(session, parsed, cancellationToken);
                    return false;
                }));
            }

            menuItems.Add(("Q", isZh ? "退出 (Quit)" : "Quit", () => Task.FromResult(true)));

            var selectedIndex = await PromptMenuSelectionAsync(
                isZh ? "请选择要执行的操作：" : "Select an action:",
                menuItems.Select(m => $"[{m.Key}] {m.Label}").ToList(),
                menuItems.Select(m => m.Key).ToList(),
                isZh);

            if (selectedIndex < 0 || selectedIndex >= menuItems.Count)
            {
                return 0;
            }

            var shouldExit = await menuItems[selectedIndex].Action();
            if (shouldExit)
            {
                return 0;
            }
        }

        return 0;
    }

    private async Task ExecuteInteractiveStepSequenceAsync(
        ISetupIpcSession session,
        IReadOnlyList<string> stepIds,
        bool completeAtEnd,
        bool isZh,
        CancellationToken cancellationToken)
    {
        for (var i = 0; i < stepIds.Count; i++)
        {
            var isLast = i == stepIds.Count - 1;
            var ok = await ExecuteInteractiveSingleStepAsync(
                session,
                stepIds[i],
                completeAfter: completeAtEnd && isLast,
                isZh,
                cancellationToken);

            if (!ok)
            {
                return;
            }
        }
    }

    private async Task<bool> ExecuteInteractiveSingleStepAsync(
        ISetupIpcSession session,
        string stepId,
        bool completeAfter,
        bool isZh,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var schemaResp = await session.SendAsync(new SetupIpcRequest
            {
                Command = SetupIpcCommandNames.GetSchema
            }, cancellationToken);

            var step = schemaResp.Schema?.Steps.FirstOrDefault(
                s => string.Equals(s.StepId, stepId, StringComparison.OrdinalIgnoreCase));

            if (step == null || schemaResp.Schema == null)
            {
                await _error.WriteLineAsync($"Step '{stepId}' not available.");
                return false;
            }

            await _output.WriteLineAsync();
            await _output.WriteLineAsync($"─── {step.Title} ({step.StepId}) ───");
            if (!string.IsNullOrWhiteSpace(step.Description))
            {
                await _output.WriteLineAsync(step.Description);
            }

            var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

            foreach (var field in step.Fields)
            {
                if (field.Visibility != null && !field.Visibility.IsSatisfied(values))
                {
                    continue;
                }

                var entered = await PromptFieldValueAsync(field, isZh);
                if (field.IsSecret && field.HasExistingValue && string.IsNullOrEmpty(entered))
                {
                    // Omit key so existing secret is preserved when user presses Enter on an already-configured secret.
                    continue;
                }

                values[field.Key] = entered;
            }

            await _output.WriteLineAsync(isZh ? "正在校验并应用配置..." : "Validating and applying configuration...");
            var applyResp = await session.SendAsync(new SetupIpcRequest
            {
                Command = SetupIpcCommandNames.ApplyStep,
                StepId = step.StepId,
                ConcurrencyStamp = schemaResp.Schema.Status.ConcurrencyStamp,
                Values = values,
                CompleteAfterApply = completeAfter
            }, cancellationToken);

            if (!applyResp.Succeeded || applyResp.ExecutionResult == null)
            {
                await WriteValidationIssuesAsync(
                    applyResp.ErrorMessage ?? applyResp.ExecutionResult?.Message,
                    applyResp.ExecutionResult?.Issues);

                var retry = await PromptYesNoAsync(
                    isZh ? "是否重新填写此步骤？" : "Retry entering values for this step?",
                    defaultYes: true);
                if (retry)
                {
                    continue;
                }
                return false;
            }

            await _output.WriteLineAsync($"[OK] {applyResp.ExecutionResult.Message ?? "Applied successfully."}");

            if (applyResp.ExecutionResult.RequiresHostReload)
            {
                await _output.WriteLineAsync(isZh
                    ? "正在平滑重载服务容器以使新配置生效，请稍候..."
                    : "Reloading service container for changes to take effect...");
                await session.WaitForReloadAsync(cancellationToken);
                await _output.WriteLineAsync(isZh ? "[OK] 服务容器已平滑重载完成。" : "[OK] Container reloaded.");
            }

            return true;
        }

        return false;
    }

    private async Task<string?> PromptFieldValueAsync(SetupFieldDescriptorModel field, bool isZh)
    {
        await _output.WriteLineAsync();
        if (!string.IsNullOrWhiteSpace(field.Description))
        {
            await _output.WriteLineAsync($"  ({field.Description})");
        }

        if (field.InputType == SetupFieldInputType.Select && field.Options.Count > 0)
        {
            var current = field.CurrentValue ?? field.DefaultValue;
            var defaultIdx = Math.Max(0, field.Options.FindIndex(
                o => string.Equals(o.Value, current, StringComparison.OrdinalIgnoreCase)));

            var labels = field.Options
                .Select((o, i) => $"[{i + 1}] {(string.IsNullOrWhiteSpace(o.Description) ? o.Label : $"{o.Label} — {o.Description}")}")
                .ToList();
            var keys = field.Options
                .Select((_, i) => (i + 1).ToString(CultureInfo.InvariantCulture))
                .ToList();

            var idx = await PromptMenuSelectionAsync(
                $"  {field.DisplayName}:",
                labels,
                keys,
                isZh,
                defaultIdx);

            return field.Options[Math.Clamp(idx, 0, field.Options.Count - 1)].Value;
        }

        if (field.InputType == SetupFieldInputType.MultiSelect && field.Options.Count > 0)
        {
            for (var i = 0; i < field.Options.Count; i++)
            {
                await _output.WriteLineAsync($"    [{i + 1}] {field.Options[i].Label} ({field.Options[i].Value})");
            }
            var fallback = field.CurrentValue ?? field.DefaultValue ?? string.Empty;
            await _output.WriteAsync(isZh
                ? $"  {field.DisplayName} (输入序号或值，逗号分隔) [{fallback}]: "
                : $"  {field.DisplayName} (comma-separated numbers or values) [{fallback}]: ");
            var line = (await _input.ReadLineAsync())?.Trim();
            if (string.IsNullOrEmpty(line))
            {
                return fallback;
            }

            var resolved = new List<string>();
            foreach (var token in line.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num) &&
                    num >= 1 && num <= field.Options.Count)
                {
                    resolved.Add(field.Options[num - 1].Value);
                }
                else
                {
                    resolved.Add(token);
                }
            }
            return string.Join(",", resolved.Distinct(StringComparer.OrdinalIgnoreCase));
        }

        if (field.InputType == SetupFieldInputType.Boolean)
        {
            var cur = field.CurrentValue ?? field.DefaultValue ?? "false";
            var defYes = string.Equals(cur, "true", StringComparison.OrdinalIgnoreCase) || cur == "1";
            var yes = await PromptYesNoAsync($"  {field.DisplayName}", defYes);
            return yes ? "true" : "false";
        }

        if (field.InputType == SetupFieldInputType.Password || field.IsSecret)
        {
            var hint = field.HasExistingValue
                ? (isZh ? " (已配置，直接回车保持不变)" : " (configured; press Enter to keep)")
                : (field.IsRequired ? " *" : "");
            await _output.WriteAsync($"  {field.DisplayName}{hint}: ");
            return await ReadMaskedPasswordAsync();
        }

        var defaultVal = field.CurrentValue ?? field.DefaultValue;
        var bracket = !string.IsNullOrEmpty(defaultVal) ? $" [{defaultVal}]" : "";
        var reqStar = field.IsRequired && string.IsNullOrEmpty(defaultVal) ? " *" : "";
        await _output.WriteAsync($"  {field.DisplayName}{reqStar}{bracket}: ");
        var inputLine = await _input.ReadLineAsync();
        if (string.IsNullOrEmpty(inputLine) && defaultVal != null)
        {
            return defaultVal;
        }

        return inputLine;
    }

    private async Task<int> PromptMenuSelectionAsync(
        string promptTitle,
        IReadOnlyList<string> itemLabels,
        IReadOnlyList<string> itemShortKeys,
        bool isZh,
        int defaultIndex = 0)
    {
        if (ReferenceEquals(_input, Console.In) && !Console.IsInputRedirected && !Console.IsOutputRedirected)
        {
            try
            {
                return RunArrowKeyMenu(promptTitle, itemLabels, defaultIndex, isZh);
            }
            catch
            {
                // Fall back to line-based menu if terminal cursor APIs are unsupported.
            }
        }

        await _output.WriteLineAsync(promptTitle);
        for (var i = 0; i < itemLabels.Count; i++)
        {
            await _output.WriteLineAsync($"  {itemLabels[i]}");
        }

        var defKey = itemShortKeys[Math.Clamp(defaultIndex, 0, itemShortKeys.Count - 1)];
        await _output.WriteAsync(isZh ? $"请输入选项 [{defKey}]: " : $"Enter choice [{defKey}]: ");
        var raw = (await _input.ReadLineAsync())?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return defaultIndex;
        }

        for (var i = 0; i < itemShortKeys.Count; i++)
        {
            if (string.Equals(itemShortKeys[i], raw, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num) &&
            num >= 1 && num <= itemLabels.Count)
        {
            return num - 1;
        }

        return defaultIndex;
    }

    private static int RunArrowKeyMenu(
        string promptTitle,
        IReadOnlyList<string> itemLabels,
        int defaultIndex,
        bool isZh)
    {
        var selected = Math.Clamp(defaultIndex, 0, itemLabels.Count - 1);
        Console.WriteLine(promptTitle);
        Console.WriteLine(isZh ? "  (使用 ↑/↓ 方向键选择，Enter 确认)" : "  (Use Up/Down arrows and press Enter)");

        var topLine = Console.CursorTop;
        while (true)
        {
            Console.SetCursorPosition(0, topLine);
            for (var i = 0; i < itemLabels.Count; i++)
            {
                var prefix = i == selected ? "  > " : "    ";
                var line = prefix + itemLabels[i];
                Console.Write(line.PadRight(Math.Max(line.Length, Math.Min(Console.BufferWidth - 1, 76))));
                Console.WriteLine();
            }

            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.UpArrow)
            {
                selected = (selected - 1 + itemLabels.Count) % itemLabels.Count;
            }
            else if (key.Key == ConsoleKey.DownArrow)
            {
                selected = (selected + 1) % itemLabels.Count;
            }
            else if (key.Key == ConsoleKey.Enter)
            {
                return selected;
            }
            else if (key.Key == ConsoleKey.Q || key.Key == ConsoleKey.Escape)
            {
                return itemLabels.Count - 1;
            }
        }
    }

    private async Task<bool> PromptYesNoAsync(string label, bool defaultYes)
    {
        var suffix = defaultYes ? "[Y/n]" : "[y/N]";
        await _output.WriteAsync($"{label} {suffix}: ");
        var line = (await _input.ReadLineAsync())?.Trim();
        if (string.IsNullOrEmpty(line))
        {
            return defaultYes;
        }

        return line.StartsWith("y", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> ReadMaskedPasswordAsync()
    {
        if (!ReferenceEquals(_input, Console.In) || Console.IsInputRedirected)
        {
            return (await _input.ReadLineAsync()) ?? string.Empty;
        }

        var sb = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                await _output.WriteLineAsync();
                return sb.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (sb.Length > 0)
                {
                    sb.Length -= 1;
                    await _output.WriteAsync("\b \b");
                }
                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                sb.Append(key.KeyChar);
                await _output.WriteAsync("*");
            }
        }
    }

    private async Task WriteValidationIssuesAsync(
        string? summary,
        IReadOnlyList<SetupValidationIssueModel>? issues)
    {
        if (!string.IsNullOrWhiteSpace(summary))
        {
            await _error.WriteLineAsync($"[ERROR] {summary}");
        }

        if (issues == null)
        {
            return;
        }

        foreach (var issue in issues)
        {
            if (!string.IsNullOrWhiteSpace(issue.FieldKey))
            {
                await _error.WriteLineAsync($"  - {issue.FieldKey}: {issue.Message}");
            }
            else if (!string.Equals(issue.Message, summary, StringComparison.Ordinal))
            {
                await _error.WriteLineAsync($"  - {issue.Message}");
            }
        }
    }

    private async Task WriteFailureAsync(bool jsonOutput, string? code, string? message)
    {
        if (jsonOutput)
        {
            var payload = JsonSerializer.Serialize(new
            {
                succeeded = false,
                errorCode = code ?? "Setup:Error",
                errorMessage = message ?? "Operation failed."
            }, SetupJsonSerializer.IndentedOptions);
            await _output.WriteLineAsync(payload);
            return;
        }

        await _error.WriteLineAsync($"[ERROR] ({code ?? "Setup:Error"}) {message}");
    }

    private async Task<int> UnknownCommandAsync(string command)
    {
        await _error.WriteLineAsync($"Unknown command '{command}'. Run 'gsx-setup --help' for usage.");
        return 1;
    }

    private void WriteHelp()
    {
        _output.WriteLine("""
            gsx-setup — Cross-Platform Host Initialization & Maintenance CLI

            USAGE:
              gsx-setup [wizard] [options]
              gsx-setup status [options]
              gsx-setup steps [options]
              gsx-setup get --step <stepId> [--field <key>] [options]
              gsx-setup test --step <stepId> --set <Key=Value> [--set <Key2=Value2> ...] [options]
              gsx-setup set --step <stepId> --set <Key=Value> [--set <Key2=Value2> ...] [--complete] [options]
              gsx-setup apply --file <path.json> [--complete] [options]
              gsx-setup complete [options]
              gsx-setup reload [options]

            EXAMPLES:
              # Launch interactive TUI wizard on Windows / Linux / macOS host:
              gsx-setup --host-dir /opt/app

              # Reset forgotten administrator username and/or password on Linux host:
              gsx-setup set --step admin-account --set UserName=admin --set "Password=NewStrongPass123!" --host-dir /opt/app

              # Switch database provider & connection string and hot-reload host in-process:
              gsx-setup set --step database --set Provider=PostgreSql --set "ConnectionString=Host=127.0.0.1;Database=app;Username=postgres;Password=secret" --host-dir /opt/app

            OPTIONS:
              --host-dir <dir>       Host content root directory (defaults to current working directory)
              --host-dll <file.dll>  Explicit host entry assembly for offline headless mode
              --step <stepId>        Target setup step identifier
              --field <fieldKey>     Target field key (for 'get')
              --set <Key=Value>      Field value assignment (repeatable)
              --file <path.json>     JSON batch file mapping stepId -> { fieldKey: value }
              --stamp <stamp>        Optional optimistic ConcurrencyStamp
              --complete             Mark system initialization complete after applying
              --lang <zh-Hans|en>    Display & validation language
              --online-only          Fail instead of launching offline headless mode when host is stopped
              --no-wait-reload       Return immediately without waiting for in-process host reload
              --json                 Output structured JSON
              -h, --help             Show help
            """);
    }

    private static string DetectDefaultCulture()
    {
        var ui = CultureInfo.CurrentUICulture.Name;
        if (ui.StartsWith("en", StringComparison.OrdinalIgnoreCase))
        {
            return "en";
        }

        return "zh-Hans";
    }

    private static bool IsChinese(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
        {
            return !CultureInfo.CurrentUICulture.Name.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        }

        return culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ParsedArgs
    {
        public string Command { get; private set; } = string.Empty;
        public string? HostDirectory { get; private set; }
        public string? HostAssemblyPath { get; private set; }
        public string? Transport { get; private set; }
        public string? Address { get; private set; }
        public string? AuthToken { get; private set; }
        public string? StepId { get; private set; }
        public string? FieldKey { get; private set; }
        public string? FilePath { get; private set; }
        public string? ConcurrencyStamp { get; private set; }
        public string? Language { get; private set; }
        public bool CompleteSetup { get; private set; }
        public bool OnlineOnly { get; private set; }
        public bool NoWaitReload { get; private set; }
        public bool JsonOutput { get; private set; }
        public bool ShowHelp { get; private set; }
        public Dictionary<string, string?> KeyValues { get; } = new(StringComparer.OrdinalIgnoreCase);

        public static ParsedArgs Parse(string[] args)
        {
            var result = new ParsedArgs();
            var i = 0;

            if (i < args.Length && !args[i].StartsWith('-'))
            {
                result.Command = args[i].ToLowerInvariant();
                if (result.Command == "help")
                {
                    result.ShowHelp = true;
                    return result;
                }
                i++;
            }

            while (i < args.Length)
            {
                var arg = args[i];
                switch (arg.ToLowerInvariant())
                {
                    case "-h":
                    case "--help":
                        result.ShowHelp = true;
                        break;

                    case "--host-dir":
                        if (i + 1 < args.Length) result.HostDirectory = args[++i];
                        break;

                    case "--host-dll":
                        if (i + 1 < args.Length) result.HostAssemblyPath = args[++i];
                        break;

                    case "--ipc-transport":
                        if (i + 1 < args.Length) result.Transport = args[++i];
                        break;

                    case "--ipc-address":
                        if (i + 1 < args.Length) result.Address = args[++i];
                        break;

                    case "--ipc-token":
                        if (i + 1 < args.Length) result.AuthToken = args[++i];
                        break;

                    case "-s":
                    case "--step":
                        if (i + 1 < args.Length) result.StepId = args[++i];
                        break;

                    case "-f":
                    case "--field":
                        if (i + 1 < args.Length) result.FieldKey = args[++i];
                        break;

                    case "--file":
                        if (i + 1 < args.Length) result.FilePath = args[++i];
                        break;

                    case "--stamp":
                        if (i + 1 < args.Length) result.ConcurrencyStamp = args[++i];
                        break;

                    case "-l":
                    case "--lang":
                        if (i + 1 < args.Length) result.Language = args[++i];
                        break;

                    case "--set":
                        if (i + 1 < args.Length)
                        {
                            var pair = args[++i];
                            var eqIdx = pair.IndexOf('=');
                            if (eqIdx > 0)
                            {
                                var k = pair[..eqIdx].Trim();
                                var v = pair[(eqIdx + 1)..];
                                result.KeyValues[k] = v;
                            }
                        }
                        break;

                    case "--complete":
                        result.CompleteSetup = true;
                        break;

                    case "--online-only":
                        result.OnlineOnly = true;
                        break;

                    case "--no-wait-reload":
                        result.NoWaitReload = true;
                        break;

                    case "--json":
                        result.JsonOutput = true;
                        break;
                }

                i++;
            }

            return result;
        }
    }
}
