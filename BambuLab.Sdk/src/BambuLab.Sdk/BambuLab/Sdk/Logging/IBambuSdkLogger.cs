using System;

namespace BambuLab.Sdk.Logging;

public interface IBambuSdkLogger
{
    void Debug(string message);
    void Info(string message);
    void Warning(string message, Exception? exception = null);
    void Error(string message, Exception? exception = null);
}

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
