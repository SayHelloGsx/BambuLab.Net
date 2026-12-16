using System;
using System.Threading;
using System.Threading.Tasks;
using Gsx.MiHome.Accounts;
using Gsx.MiHome.Permissions;
using Gsx.MiHome.Speakers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using MiHome.Sdk;
using MiHome.Sdk.Http;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Timing;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace Gsx.MiHome.Security;

public class MiHomeCredentialProtector : IMiHomeCredentialProtector, ITransientDependency
{
    private readonly IStringEncryptionService _encryptionService;

    public MiHomeCredentialProtector(IStringEncryptionService encryptionService)
    {
        _encryptionService = encryptionService;
    }

    public string? Encrypt(string? plainText) =>
        string.IsNullOrWhiteSpace(plainText) ? null : _encryptionService.Encrypt(plainText);

    public string? Decrypt(string? cipherText) =>
        string.IsNullOrWhiteSpace(cipherText) ? null : _encryptionService.Decrypt(cipherText);
}
