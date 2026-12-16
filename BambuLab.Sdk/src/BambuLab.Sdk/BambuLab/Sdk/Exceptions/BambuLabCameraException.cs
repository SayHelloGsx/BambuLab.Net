using System;
using System.Collections.Generic;

namespace BambuLab.Sdk.Exceptions;

public class BambuLabCameraException : BambuLabSdkException
{
    public BambuLabCameraException(string errorCode, string? message = null, Exception? innerException = null)
        : base(errorCode, message ?? errorCode, innerException!)
    {
    }
}
