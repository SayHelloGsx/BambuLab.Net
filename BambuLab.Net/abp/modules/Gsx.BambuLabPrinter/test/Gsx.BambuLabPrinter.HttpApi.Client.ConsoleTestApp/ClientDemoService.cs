using System;
using System.Threading.Tasks;
using Gsx.BambuLabPrinter.Devices;
using Volo.Abp.DependencyInjection;

namespace Gsx.BambuLabPrinter;

public class ClientDemoService : ITransientDependency
{
    private readonly IDeviceAppService _deviceAppService;

    public ClientDemoService(IDeviceAppService deviceAppService)
    {
        _deviceAppService = deviceAppService;
    }

    public async Task RunAsync()
    {
        Console.WriteLine("Querying Bambu Lab devices through dynamic HTTP proxy...");
        var result = await _deviceAppService.GetListAsync(new DeviceGetListInput());
        Console.WriteLine($"Total devices visible: {result.TotalCount}");
    }
}
