using Gsx.BambuLabPrinter.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Users.EntityFrameworkCore;

namespace Gsx.BambuLabPrinter.Users;

public class EfCoreBambuLabPrinterUserRepository : EfCoreUserRepositoryBase<IBambuLabPrinterDbContext, BambuLabPrinterUser>, IBambuLabPrinterUserRepository
{
    public EfCoreBambuLabPrinterUserRepository(IDbContextProvider<IBambuLabPrinterDbContext> dbContextProvider) : base(dbContextProvider)
    {
    }
}

