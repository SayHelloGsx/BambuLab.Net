using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Exceptions;

public class BambuLabSdkException : Exception
{
    protected virtual Dictionary<string, string> CustomData { get; } = new();

    public IReadOnlyDictionary<string, string> Details => CustomData;

    public string ErrorCode { get; }

    public BambuLabSdkException(string errorCode)
        : base($"BambuLab SDK error: {errorCode}")
    {
        ErrorCode = errorCode;
    }

    public BambuLabSdkException(string errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    public BambuLabSdkException(string errorCode, string message, Exception innerException)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
    }

    public virtual BambuLabSdkException WithData(string key, string? value)
    {
        CustomData[key] = value ?? string.Empty;
        return this;
    }
}

public class BambuLabFtpException : BambuLabSdkException
{
    public BambuLabFtpException(string errorCode, string? message = null, Exception? innerException = null)
        : base(errorCode, message ?? errorCode, innerException!)
    {
    }
}

public class BambuLabCameraException : BambuLabSdkException
{
    public BambuLabCameraException(string errorCode, string? message = null, Exception? innerException = null)
        : base(errorCode, message ?? errorCode, innerException!)
    {
    }
}
