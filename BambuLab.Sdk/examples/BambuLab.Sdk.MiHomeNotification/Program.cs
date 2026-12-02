using BambuLab.Sdk.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MiHome.Net.Dto;
using MiHome.Net.Middleware;
using MiHome.Net.Service;

namespace BambuLab.Sdk.MiHomeNotification;

internal class Program
{
    static async Task Main(string[] args)
    {
        var host = await RegisterServiceAsync();
        var miHomeDriver = host.Services.GetRequiredService<IMiHomeDriver>();

        await Console.Out.WriteLineAsync("Listening... Press any key to exit...");
        await using var printer = await ConnectToPrinterAsync(host.Services.GetRequiredService<IConfiguration>());

        printer.OnPrintStatusChanged += async (status, gcodeState) =>
        {
            await Console.Out.WriteLineAsync($"Status changed. PrintStatus: {status}, GcodeState: {gcodeState}");

            var needNotification = gcodeState == GcodeStateEnum.PAUSE || status switch
            {
                PrintStatusEnum.M400_PAUSE or
                PrintStatusEnum.PAUSED_FILAMENT_RUNOUT or
                PrintStatusEnum.PAUSED_USER or
                PrintStatusEnum.PAUSED_FRONT_COVER_FALLING or
                PrintStatusEnum.PAUSED_NOZZLE_TEMPERATURE_MALFUNCTION or
                PrintStatusEnum.PAUSED_HEAT_BED_TEMPERATURE_MALFUNCTION or
                PrintStatusEnum.PAUSED_SKIPPED_STEP or
                PrintStatusEnum.PAUSED_AMS_LOST or
                PrintStatusEnum.PAUSED_LOW_FAN_SPEED_HEAT_BREAK or
                PrintStatusEnum.PAUSED_CHAMBER_TEMPERATURE_CONTROL_ERROR or
                PrintStatusEnum.PAUSED_USER_GCODE or
                PrintStatusEnum.PAUSED_NOZZLE_FILAMENT_COVERED_DETECTED or
                PrintStatusEnum.PAUSED_CUTTER_ERROR or
                PrintStatusEnum.PAUSED_FIRST_LAYER_ERROR or
                PrintStatusEnum.PAUSED_NOZZLE_CLOG or
                PrintStatusEnum.PAUSED_FILAMENT_TANGLE_DETECTED => true,
                _ => false
            };

            if (needNotification)
            {
                await Console.Out.WriteLineAsync($"The print task has been paused. Time:{DateTime.Now}, PrintStatus: {status}, GcodeState: {gcodeState}");
                await SendNotificationAsync(miHomeDriver, "打印任务暂停，请检查打印机状态！");
            }
        };

        while (!Console.KeyAvailable)
        {
            await Task.Delay(1000);
        }
    }

    static Task<IHost> RegisterServiceAsync()
    {
        var cfgBuilder = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", true, true)
            .AddJsonFile("appsettings.secrets.json", true, true)
            .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")}.json", optional: true, reloadOnChange: true);

        var configuration = cfgBuilder.Build();
        var hostBuilder = Host.CreateDefaultBuilder();

        hostBuilder.ConfigureServices(services => services.AddMiHomeDriver(x =>
        {
            x.UserName = configuration["MiHome:Account"] ?? string.Empty;
            x.Password = configuration["MiHome:Password"] ?? string.Empty;
        }));

        hostBuilder.ConfigureAppConfiguration((_, builder) =>
        {
            builder.AddConfiguration(configuration);
        });

        return Task.FromResult(hostBuilder.Build());
    }

    static async Task SendNotificationAsync(IMiHomeDriver miHomeDriver, string message)
    {
        var deviceList = await miHomeDriver.Cloud.GetDeviceListAsync();
        var xiaoai = deviceList.First(it => it.Name.Equals("小爱音箱Pro"));

        await miHomeDriver.Cloud.CallActionAsync(new CallActionInputDto
        {
            Did = xiaoai.Did,
            Aiid = 1,
            Siid = 5,
            In = new List<string> { message }
        });
    }

    static async Task<IPrinter> ConnectToPrinterAsync(IConfiguration configuration)
    {
        using var chinaCloud = new ChinaBambuLabCloudRequester();
        await chinaCloud.LoginAsync(
            configuration["BambuLab:Account"] ?? string.Empty,
            configuration["BambuLab:Password"] ?? string.Empty);

        var devices = await chinaCloud.GetBoundDevicesAsync();
        var serial = devices[0].DevId;
        var accessToken = chinaCloud.AccessToken!;

        var printer = new ChinaCloudPrinter(accessToken, serial, chinaCloud.UserName);
        await printer.ConnectAsync();
        return printer;
    }
}
