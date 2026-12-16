using System;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Accounts;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Permissions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Users;

namespace Gsx.BambuLabPrinter.Security;

public interface IBambuCredentialProtector
{
    string? Encrypt(string? plainText);
    string? Decrypt(string? cipherText);
}
