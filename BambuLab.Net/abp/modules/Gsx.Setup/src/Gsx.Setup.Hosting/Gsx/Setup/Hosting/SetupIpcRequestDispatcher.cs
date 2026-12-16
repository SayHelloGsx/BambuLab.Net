using System;
using System.IO;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Gsx.Setup.Protocol;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Localization;

namespace Gsx.Setup.Hosting;

public class SetupIpcRequestDispatcher
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ISetupHostReloadCoordinator _reloadCoordinator;
    private readonly ILogger<SetupIpcRequestDispatcher> _logger;

    public SetupIpcRequestDispatcher(
        IServiceScopeFactory scopeFactory,
        ISetupHostReloadCoordinator reloadCoordinator,
        ILogger<SetupIpcRequestDispatcher> logger)
    {
        _scopeFactory = scopeFactory;
        _reloadCoordinator = reloadCoordinator;
        _logger = logger;
    }

    public async Task<SetupIpcResponse> DispatchAsync(
        SetupIpcRequest request,
        string expectedAuthToken,
        CancellationToken cancellationToken = default)
    {
        if (!FixedTimeEqualsString(request.AuthToken, expectedAuthToken))
        {
            return SetupIpcResponse.Fail(
                request.RequestId,
                "Setup:UnauthorizedIpc",
                "Local IPC authentication token verification failed. Ensure you have permission to read the host's App_Data token file.");
        }

        using var cultureScope = !string.IsNullOrWhiteSpace(request.Culture)
            ? CultureHelper.Use(request.Culture!)
            : null;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var setupManager = scope.ServiceProvider.GetRequiredService<SetupManager>();

        try
        {
            switch (request.Command)
            {
                case SetupIpcCommandNames.Ping:
                case SetupIpcCommandNames.GetStatus:
                {
                    var status = await setupManager.GetStatusAsync(cancellationToken);
                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = true,
                        Status = status
                    };
                }

                case SetupIpcCommandNames.GetSchema:
                {
                    var schema = await setupManager.GetSchemaAsync(SetupExecutionChannel.LocalCli, cancellationToken);
                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = true,
                        Schema = schema,
                        Status = schema.Status
                    };
                }

                case SetupIpcCommandNames.ValidateStep:
                {
                    if (string.IsNullOrWhiteSpace(request.StepId))
                    {
                        return SetupIpcResponse.Fail(request.RequestId, SetupErrorCodes.StepNotFound, "StepId is required.");
                    }

                    var validation = await setupManager.ValidateStepAsync(
                        SetupExecutionChannel.LocalCli,
                        request.StepId!,
                        request.Values,
                        cancellationToken);

                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = validation.Succeeded,
                        ErrorMessage = validation.Succeeded ? null : validation.SummaryMessage,
                        ValidationResult = validation
                    };
                }

                case SetupIpcCommandNames.ApplyStep:
                {
                    if (string.IsNullOrWhiteSpace(request.StepId))
                    {
                        return SetupIpcResponse.Fail(request.RequestId, SetupErrorCodes.StepNotFound, "StepId is required.");
                    }

                    var stamp = request.ConcurrencyStamp;
                    if (string.IsNullOrWhiteSpace(stamp))
                    {
                        var current = await setupManager.GetStatusAsync(cancellationToken);
                        stamp = current.ConcurrencyStamp;
                    }

                    var execResult = await setupManager.ApplyStepAsync(
                        SetupExecutionChannel.LocalCli,
                        request.StepId!,
                        stamp!,
                        request.Values,
                        request.CompleteAfterApply,
                        cancellationToken);

                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = execResult.Succeeded,
                        ErrorMessage = execResult.Succeeded ? null : execResult.Message,
                        ExecutionResult = execResult
                    };
                }

                case SetupIpcCommandNames.CompleteSetup:
                {
                    var stamp = request.ConcurrencyStamp;
                    if (string.IsNullOrWhiteSpace(stamp))
                    {
                        var current = await setupManager.GetStatusAsync(cancellationToken);
                        stamp = current.ConcurrencyStamp;
                    }

                    var status = await setupManager.CompleteSetupAsync(
                        SetupExecutionChannel.LocalCli,
                        stamp!,
                        cancellationToken);

                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = true,
                        Status = status
                    };
                }

                case SetupIpcCommandNames.ReloadHost:
                {
                    _reloadCoordinator.RequestReload("Manual reload requested via LocalCli.");
                    var status = await setupManager.GetStatusAsync(cancellationToken);
                    return new SetupIpcResponse
                    {
                        RequestId = request.RequestId,
                        Succeeded = true,
                        Status = status
                    };
                }

                default:
                    return SetupIpcResponse.Fail(
                        request.RequestId,
                        "Setup:UnknownCommand",
                        $"Unsupported IPC command '{request.Command}'.");
            }
        }
        catch (BusinessException bex)
        {
            return SetupIpcResponse.Fail(
                request.RequestId,
                bex.Code ?? SetupErrorCodes.ExecutionFailed,
                bex.Message);
        }
        catch (AbpDbConcurrencyException cex)
        {
            return SetupIpcResponse.Fail(
                request.RequestId,
                "Setup:ConcurrencyConflict",
                cex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception while executing setup IPC command {Command}.", request.Command);
            return SetupIpcResponse.Fail(
                request.RequestId,
                SetupErrorCodes.ExecutionFailed,
                ex.Message);
        }
    }

    private static bool FixedTimeEqualsString(string? left, string? right)
    {
        if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
        {
            return false;
        }

        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}
