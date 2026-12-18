using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Exceptions;
using FluentFTP;
using FluentFTP.BouncyCastle;

namespace BambuLab.Sdk.Ftp;

public class BambuLabFtpClient : IAsyncDisposable
{
    protected string ServerIp { get; }
    protected int Port { get; }
    protected string User { get; }
    protected string AccessCode { get; }

    public BambuLabFtpClient(string serverIp, string accessCode, string user = "bblp", int port = 990)
    {
        ServerIp = serverIp;
        Port = port;
        User = user;
        AccessCode = accessCode;
    }

    protected virtual AsyncFtpClient CreateClient()
    {
        return new AsyncFtpClient(ServerIp, new NetworkCredential(User, AccessCode), Port, new FtpConfig
        {
            EncryptionMode = FtpEncryptionMode.Implicit,
            DataConnectionEncryption = true,
            DataConnectionType = FtpDataConnectionType.PASV,
            ValidateAnyCertificate = true,
            CustomStream = typeof(BouncyCastleFtpStream),
            CustomStreamConfig = new BouncyCastleFtpConfig
            {
                RequireSessionResumption = true,
                AllowLegacyResumption = true
            },
            ConnectTimeout = 15000,
            ReadTimeout = 30000,
            DataConnectionConnectTimeout = 15000,
            DataConnectionReadTimeout = 30000
        });
    }

    private async Task<T> RunSessionAsync<T>(Func<AsyncFtpClient, CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ServerIp) || string.IsNullOrWhiteSpace(AccessCode))
        {
            throw new BambuLabFtpException(ErrorCodes.Ftp.LanConfigurationRequired, "LAN IP address and LAN access code are required for FTPS operations.");
        }

        await using var client = CreateClient();
        try
        {
            await client.Connect(cancellationToken);
            return await operation(client, cancellationToken);
        }
        catch (BambuLabSdkException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new BambuLabFtpException(ErrorCodes.Ftp.OperationFailed, $"FTPS operation on {ServerIp}:{Port} failed: {ex.Message}", ex);
        }
        finally
        {
            if (client.IsConnected)
            {
                try
                {
                    await client.Disconnect(CancellationToken.None);
                }
                catch
                {
                    // Ignore disconnect errors so the primary FTPS exception is preserved.
                }
            }
        }
    }

    public virtual Task<IReadOnlyList<FtpFileEntry>> ListFilesAsync(string remoteDirectory = "/", CancellationToken cancellationToken = default)
    {
        return RunSessionAsync<IReadOnlyList<FtpFileEntry>>(async (client, ct) =>
        {
            var items = await client.GetListing(remoteDirectory, ct);
            var list = new List<FtpFileEntry>(items.Length);
            foreach (var item in items)
            {
                list.Add(new FtpFileEntry(
                    item.Name,
                    item.FullName,
                    item.Size,
                    item.Type == FtpObjectType.Directory,
                    item.Modified.ToUniversalTime()));
            }
            return list;
        }, cancellationToken);
    }

    public virtual Task<string> UploadFileAsync(
        Stream fileStream,
        string remotePath,
        Action<double>? progressPercentCallback = null,
        CancellationToken cancellationToken = default)
    {
        return RunSessionAsync(async (client, ct) =>
        {
            var normalizedPath = remotePath.StartsWith('/') ? remotePath : "/" + remotePath;
            IProgress<FtpProgress>? progress = progressPercentCallback == null
                ? null
                : new Progress<FtpProgress>(p => progressPercentCallback(p.Progress));

            var status = await client.UploadStream(fileStream, normalizedPath, FtpRemoteExists.Overwrite, createRemoteDir: true, progress: progress, token: ct);
            if (status == FtpStatus.Failed)
            {
                throw new BambuLabFtpException(ErrorCodes.Ftp.OperationFailed, $"Uploading '{normalizedPath}' failed.");
            }

            return normalizedPath;
        }, cancellationToken);
    }

    public virtual Task<byte[]> DownloadBytesAsync(string remotePath, CancellationToken cancellationToken = default)
    {
        return RunSessionAsync(async (client, ct) =>
        {
            using var ms = new MemoryStream();
            var ok = await client.DownloadStream(ms, remotePath, token: ct);
            if (!ok)
            {
                throw new BambuLabFtpException(ErrorCodes.Ftp.OperationFailed, $"Downloading '{remotePath}' failed.");
            }

            return ms.ToArray();
        }, cancellationToken);
    }

    public virtual Task DownloadToStreamAsync(string remotePath, Stream destination, CancellationToken cancellationToken = default)
    {
        return RunSessionAsync(async (client, ct) =>
        {
            var ok = await client.DownloadStream(destination, remotePath, token: ct);
            if (!ok)
            {
                throw new BambuLabFtpException(ErrorCodes.Ftp.OperationFailed, $"Downloading '{remotePath}' failed.");
            }

            return true;
        }, cancellationToken);
    }

    public virtual Task<string> DeleteFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        return RunSessionAsync(async (client, ct) =>
        {
            await client.DeleteFile(filePath, ct);
            return filePath;
        }, cancellationToken);
    }

    public virtual Task<bool> FileExistsAsync(string filePath, CancellationToken cancellationToken = default)
    {
        return RunSessionAsync((client, ct) => client.FileExists(filePath, ct), cancellationToken);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
