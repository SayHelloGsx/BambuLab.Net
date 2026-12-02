using BambuLab.Sdk.Http;

namespace BambuLab.Sdk.ExampleConsole;

internal class Program
{
    static async Task Main(string[] args)
    {
        using var chinaCloud = new ChinaBambuLabCloudRequester();
        var loginResult = await chinaCloud.LoginWithPasswordAsync("example@email.com", "password");

        if (loginResult.Status == BambuCloudLoginStatus.VerificationCodeRequired)
        {
            Console.Write("Enter email verification code: ");
            var code = Console.ReadLine() ?? string.Empty;
            loginResult = await chinaCloud.LoginWithEmailCodeAsync("example@email.com", code);
        }
        else if (loginResult.Status == BambuCloudLoginStatus.TwoFactorRequired)
        {
            Console.Write("Enter 2FA TOTP code: ");
            var tfaCode = Console.ReadLine() ?? string.Empty;
            loginResult = await chinaCloud.LoginWithTfaCodeAsync(loginResult.TfaKey!, tfaCode);
        }

        if (!loginResult.IsSuccess)
        {
            Console.WriteLine($"Login failed: {loginResult.ErrorMessage}");
            return;
        }

        var devices = await chinaCloud.GetBoundDevicesAsync();
        if (devices.Count == 0)
        {
            Console.WriteLine("No bound Bambu Lab printers found.");
            return;
        }

        var target = devices[0];
        await using var printer = new ChinaCloudPrinter(chinaCloud.AccessToken!, target.DevId, chinaCloud.UserName);
        await printer.ConnectAsync();
        await Task.Delay(3000);

        var state = printer.CurrentState;
        Console.WriteLine($"Model: {state.Info.Model} | State: {state.PrintJob.GcodeState} ({state.PrintJob.CurrentStage})");
        Console.WriteLine($"Bed: {state.Temperatures.BedTemp}°C | Nozzle: {state.Temperatures.NozzleTemp}°C");
    }
}
