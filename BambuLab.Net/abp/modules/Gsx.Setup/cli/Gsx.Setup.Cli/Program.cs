using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Gsx.Setup.Cli;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var runner = new SetupCliRunner();
        return await runner.ExecuteAsync(args, cts.Token);
    }
}
