using System;

namespace BambuLab.Sdk.Logging;

public sealed class NullBambuSdkLogger : IBambuSdkLogger
{
    public static readonly NullBambuSdkLogger Instance = new();

    private NullBambuSdkLogger()
    {
    }

    public void Debug(string message) { }
    public void Info(string message) { }
    public void Warning(string message, Exception? exception = null) { }
    public void Error(string message, Exception? exception = null) { }
}
