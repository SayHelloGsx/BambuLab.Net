using BambuLab.Sdk.Ftp;
using FluentFTP;
using FluentFTP.BouncyCastle;
using Xunit;

namespace BambuLab.Sdk.Tests;

public class FtpClientTests
{
    private sealed class ExposedBambuLabFtpClient(string serverIp, string accessCode, string user = "bblp", int port = 990)
        : BambuLabFtpClient(serverIp, accessCode, user, port)
    {
        public AsyncFtpClient BuildClient() => CreateClient();
    }

    [Fact]
    public async Task CreateClient_ConfiguresImplicitFtpsWithBouncyCastleSessionResumption()
    {
        var ftpClient = new ExposedBambuLabFtpClient("192.168.31.24", "12345678");
        await using var client = ftpClient.BuildClient();

        Assert.Equal("192.168.31.24", client.Host);
        Assert.Equal(990, client.Port);
        Assert.Equal(FtpEncryptionMode.Implicit, client.Config.EncryptionMode);
        Assert.True(client.Config.DataConnectionEncryption);
        Assert.Equal(FtpDataConnectionType.PASV, client.Config.DataConnectionType);
        Assert.True(client.Config.ValidateAnyCertificate);
        Assert.Equal(typeof(BouncyCastleFtpStream), client.Config.CustomStream);

        var streamConfig = Assert.IsType<BouncyCastleFtpConfig>(client.Config.CustomStreamConfig);
        Assert.True(streamConfig.RequireSessionResumption);
        Assert.True(streamConfig.AllowLegacyResumption);
    }
}
