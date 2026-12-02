using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BambuLab.Sdk.Exceptions;

namespace BambuLab.Sdk.Camera;

public sealed record CameraStreamDescriptor(
    CameraStreamType StreamType,
    bool IsAvailable,
    string? RtspsUrl = null,
    int? Port = null);

/// <summary>
/// Pure BCL TCP+TLS client for Bambu Lab Port 6000 chamber camera streaming (P1P, P1S, A1, A1 Mini).
/// Implements the 80-byte little-endian auth packet and 16-byte JPEG frame header protocol from ha-bambulab.
/// </summary>
public sealed class BambuPort6000CameraClient
{
    public const int DefaultPort = 6000;
    public const string DefaultUsername = "bblp";
    private const int MaxFrameBytes = 10 * 1024 * 1024; // 10 MB sanity cap

    private readonly string _ipAddress;
    private readonly string _accessCode;
    private readonly string _username;
    private readonly int _port;

    public BambuPort6000CameraClient(string ipAddress, string accessCode, string username = DefaultUsername, int port = DefaultPort)
    {
        _ipAddress = ipAddress;
        _accessCode = accessCode;
        _username = username;
        _port = port;
    }

    /// <summary>
    /// Builds the 80-byte little-endian authentication packet required by Bambu Lab Port 6000:
    /// [0x40, 0x3000, 0, 0] (16 bytes) + 32-byte null-padded username + 32-byte null-padded access code.
    /// </summary>
    public static byte[] BuildAuthPacket(string accessCode, string username = DefaultUsername)
    {
        var packet = new byte[80];
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(0, 4), 0x40u);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(4, 4), 0x3000u);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(8, 4), 0u);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(12, 4), 0u);

        var userBytes = Encoding.ASCII.GetBytes(username ?? DefaultUsername);
        Array.Copy(userBytes, 0, packet, 16, Math.Min(userBytes.Length, 32));

        var codeBytes = Encoding.ASCII.GetBytes(accessCode ?? string.Empty);
        Array.Copy(codeBytes, 0, packet, 48, Math.Min(codeBytes.Length, 32));

        return packet;
    }

    public static async Task<byte[]> ReadSingleFrameFromStreamAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        var header = new byte[16];
        await ReadExactAsync(stream, header, cancellationToken);

        var payloadSize = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(0, 4));
        if (payloadSize <= 4 || payloadSize > MaxFrameBytes)
        {
            throw new BambuLabCameraException(
                ErrorCodes.Camera.InvalidFrameReceived,
                $"Invalid Port 6000 JPEG payload size: {payloadSize} bytes.");
        }

        var jpegBuffer = new byte[payloadSize];
        await ReadExactAsync(stream, jpegBuffer, cancellationToken);

        // Validate JPEG SOI marker (FF D8)
        if (jpegBuffer[0] != 0xFF || jpegBuffer[1] != 0xD8)
        {
            throw new BambuLabCameraException(
                ErrorCodes.Camera.InvalidFrameReceived,
                "Received frame on Port 6000 does not start with JPEG SOI marker (0xFFD8).");
        }

        return jpegBuffer;
    }

    public async Task<byte[]> CaptureSnapshotAsync(CancellationToken cancellationToken = default)
    {
        await foreach (var frame in ReadFramesAsync(cancellationToken).WithCancellation(cancellationToken))
        {
            return frame.ToArray();
        }

        throw new BambuLabCameraException(ErrorCodes.Camera.InvalidFrameReceived, "Camera stream closed before delivering a JPEG frame.");
    }

    public async IAsyncEnumerable<ReadOnlyMemory<byte>> ReadFramesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_ipAddress) || string.IsNullOrWhiteSpace(_accessCode))
        {
            throw new BambuLabCameraException(
                ErrorCodes.Camera.LanConfigurationRequired,
                "LAN IP address and LAN access code are required for Port 6000 camera streaming.");
        }

        using var tcpClient = new TcpClient();
        await tcpClient.ConnectAsync(_ipAddress, _port, cancellationToken);

        await using var sslStream = new SslStream(
            tcpClient.GetStream(),
            leaveInnerStreamOpen: false,
            (_, _, _, _) => true);

        await sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = _ipAddress,
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
        }, cancellationToken);

        var authPacket = BuildAuthPacket(_accessCode, _username);
        await sslStream.WriteAsync(authPacket, cancellationToken);
        await sslStream.FlushAsync(cancellationToken);

        while (!cancellationToken.IsCancellationRequested)
        {
            var jpeg = await ReadSingleFrameFromStreamAsync(sslStream, cancellationToken);
            yield return jpeg;
        }
    }

    private static async Task ReadExactAsync(Stream stream, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.Slice(totalRead), cancellationToken);
            if (read == 0)
            {
                throw new BambuLabCameraException(
                    ErrorCodes.Camera.StreamAuthenticationFailed,
                    "Port 6000 camera TLS stream closed unexpectedly (check LAN access code or simultaneous viewer limit).");
            }

            totalRead += read;
        }
    }
}
