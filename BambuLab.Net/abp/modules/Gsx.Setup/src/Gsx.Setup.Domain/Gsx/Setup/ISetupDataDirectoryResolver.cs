using System;
using System.IO;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Gsx.Setup;

public interface ISetupDataDirectoryResolver
{
    string GetContentRootDirectory();

    string GetDataDirectory();

    string EnsureDataDirectoryExists();
}
