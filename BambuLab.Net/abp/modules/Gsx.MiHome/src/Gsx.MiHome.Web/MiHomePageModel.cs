using System.Threading.Tasks;
using Gsx.MiHome.Localization;
using Gsx.MiHome.Permissions;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.Mvc.Localization;
using Volo.Abp.AspNetCore.Mvc.UI.RazorPages;
using Volo.Abp.AspNetCore.Mvc.UI.Theme.Shared;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Modularity;
using Volo.Abp.UI.Navigation;
using Volo.Abp.VirtualFileSystem;

namespace Gsx.MiHome.Web;

public abstract class MiHomePageModel : AbpPageModel
{
    protected MiHomePageModel()
    {
        LocalizationResourceType = typeof(MiHomeResource);
        ObjectMapperContext = typeof(MiHomeWebModule);
    }
}
