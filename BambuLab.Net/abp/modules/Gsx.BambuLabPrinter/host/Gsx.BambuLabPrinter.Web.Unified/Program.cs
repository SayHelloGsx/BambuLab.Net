using System;
using System.Threading.Tasks;
using Gsx.Setup.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;

namespace Gsx.BambuLabPrinter;

public class Program
{
    public async static Task<int> Main(string[] args)
    {
        var isHeadless = SetupHostRunner.IsHeadlessInvocation(args);

        var loggerConfig = new LoggerConfiguration()
#if DEBUG
            .MinimumLevel.Debug()
#else
            .MinimumLevel.Information()
#endif
            .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.Async(c => c.File("Logs/logs.txt"));

        if (!isHeadless)
        {
            loggerConfig = loggerConfig.WriteTo.Async(c => c.Console());
        }

        Log.Logger = loggerConfig.CreateLogger();

        try
        {
            if (!isHeadless)
            {
                Log.Information("Starting web host.");
            }

            return await SetupHostRunner.RunWebHostAsync<BambuLabPrinterWebUnifiedModule>(
                args,
                builder =>
                {
                    builder.Host.AddAppSettingsSecretsJson()
                        .UseAutofac()
                        .UseSerilog();
                });
        }
        catch (Exception ex)
        {
            if (ex is HostAbortedException)
            {
                throw;
            }

            Log.Fatal(ex, "Host terminated unexpectedly!");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
