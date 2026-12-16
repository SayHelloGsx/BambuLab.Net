using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Entities;

namespace Gsx.MiHome.Accounts
{
    public enum MiHomeQrLoginPollStatus
    {
        Pending = 0,
        Succeeded = 1,
        Expired = 2,
        Failed = 3
    }
}
