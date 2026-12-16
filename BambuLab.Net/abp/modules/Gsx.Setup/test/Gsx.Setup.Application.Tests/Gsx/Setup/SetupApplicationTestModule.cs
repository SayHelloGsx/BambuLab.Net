using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Gsx.Setup.Contributors;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Volo.Abp.Validation;
using Xunit;

namespace Gsx.Setup;

[DependsOn(
    typeof(SetupDomainTestModule),
    typeof(SetupApplicationModule)
)]
public class SetupApplicationTestModule : AbpModule
{
}
