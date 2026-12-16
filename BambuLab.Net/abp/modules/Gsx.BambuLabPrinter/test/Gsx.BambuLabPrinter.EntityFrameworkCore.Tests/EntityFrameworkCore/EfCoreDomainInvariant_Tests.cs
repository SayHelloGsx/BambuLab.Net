using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Gsx.BambuLabPrinter.Security;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace Gsx.BambuLabPrinter.EntityFrameworkCore;

public class EfCoreDomainInvariant_Tests : BambuLabDomainInvariant_Tests<BambuLabPrinterEntityFrameworkCoreTestModule>
{
}
