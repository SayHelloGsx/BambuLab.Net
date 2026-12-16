using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Gsx.MiHome.Permissions;
using Gsx.MiHome.Security;
using Gsx.MiHome.Speakers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Distributed;
using MiHome.Sdk;
using MiHome.Sdk.Crypto;
using MiHome.Sdk.Http;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Caching;

namespace Gsx.MiHome.Accounts;

[CacheName("MiHomeQrLoginTicket")]
public class MiHomeQrLoginCacheItem
{
    public Guid? TenantId { get; set; }
    public Guid OwnerId { get; set; }
    public string QrImageUrl { get; set; } = string.Empty;
    public string LoginUrl { get; set; } = string.Empty;
    public string LongPollUrl { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
