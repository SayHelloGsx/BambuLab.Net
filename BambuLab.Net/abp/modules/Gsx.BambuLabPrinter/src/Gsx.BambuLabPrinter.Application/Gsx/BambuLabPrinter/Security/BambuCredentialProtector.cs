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

public class BambuCredentialProtector : IBambuCredentialProtector, ITransientDependency
{
    private readonly IStringEncryptionService _encryptionService;

    public BambuCredentialProtector(IStringEncryptionService encryptionService)
    {
        _encryptionService = encryptionService;
    }

    public string? Encrypt(string? plainText)
    {
        if (string.IsNullOrWhiteSpace(plainText))
        {
            return null;
        }

        return _encryptionService.Encrypt(plainText);
    }

    public string? Decrypt(string? cipherText)
    {
        if (string.IsNullOrWhiteSpace(cipherText))
        {
            return null;
        }

        return _encryptionService.Decrypt(cipherText);
    }
}
