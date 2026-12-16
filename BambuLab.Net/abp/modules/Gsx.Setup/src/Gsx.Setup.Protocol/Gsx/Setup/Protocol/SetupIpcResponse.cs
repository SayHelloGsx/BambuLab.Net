using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Gsx.Setup.Protocol;

public sealed class SetupIpcResponse
{
    public string RequestId { get; set; } = string.Empty;

    public bool Succeeded { get; set; }

    public string? ErrorCode { get; set; }

    public string? ErrorMessage { get; set; }

    public SetupRuntimeStatusModel? Status { get; set; }

    public SetupSchemaSnapshotModel? Schema { get; set; }

    public SetupValidationResultModel? ValidationResult { get; set; }

    public SetupStepExecutionResultModel? ExecutionResult { get; set; }

    public static SetupIpcResponse Fail(string requestId, string errorCode, string errorMessage)
    {
        return new SetupIpcResponse
        {
            RequestId = requestId,
            Succeeded = false,
            ErrorCode = errorCode,
            ErrorMessage = errorMessage
        };
    }
}
