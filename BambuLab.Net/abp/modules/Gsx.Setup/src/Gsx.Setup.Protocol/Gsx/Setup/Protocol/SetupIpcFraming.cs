using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Gsx.Setup.Protocol;

public static class SetupIpcFraming
{
    public const int MaxFrameBytes = 4 * 1024 * 1024; // 4 MB

    public static async Task WriteFrameAsync<T>(
        Stream stream,
        T payload,
        CancellationToken cancellationToken = default)
    {
        var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(payload, SetupJsonSerializer.Options);
        if (jsonBytes.Length > MaxFrameBytes)
        {
            throw new InvalidOperationException($"IPC frame size {jsonBytes.Length} exceeds maximum {MaxFrameBytes} bytes.");
        }

        var lengthPrefix = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lengthPrefix, jsonBytes.Length);

        await stream.WriteAsync(lengthPrefix, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(jsonBytes, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<T?> ReadFrameAsync<T>(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        var lengthPrefix = new byte[4];
        var prefixRead = await TryReadExactAsync(stream, lengthPrefix, cancellationToken).ConfigureAwait(false);
        if (!prefixRead)
        {
            return default;
        }

        var length = BinaryPrimitives.ReadInt32BigEndian(lengthPrefix);
        if (length <= 0 || length > MaxFrameBytes)
        {
            throw new InvalidDataException($"Invalid IPC frame length: {length}.");
        }

        var buffer = new byte[length];
        var bodyRead = await TryReadExactAsync(stream, buffer, cancellationToken).ConfigureAwait(false);
        if (!bodyRead)
        {
            throw new EndOfStreamException("Unexpected end of IPC stream while reading frame body.");
        }

        return JsonSerializer.Deserialize<T>(buffer, SetupJsonSerializer.Options);
    }

    private static async Task<bool> TryReadExactAsync(
        Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(
                buffer.AsMemory(totalRead, buffer.Length - totalRead),
                cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                if (totalRead == 0)
                {
                    return false;
                }

                throw new EndOfStreamException("Unexpected EOF while reading IPC frame.");
            }

            totalRead += read;
        }

        return true;
    }

    public static string MaskConnectionStringSecrets(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return string.Empty;
        }

        var parts = connectionString.Split(';');
        var sb = new StringBuilder();
        for (var i = 0; i < parts.Length; i++)
        {
            if (i > 0)
            {
                sb.Append(';');
            }

            var part = parts[i];
            var eqIndex = part.IndexOf('=');
            if (eqIndex <= 0)
            {
                sb.Append(part);
                continue;
            }

            var key = part[..eqIndex].Trim();
            if (key.Equals("Password", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("Pwd", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("Secret", StringComparison.OrdinalIgnoreCase) ||
                key.Equals("AccessKey", StringComparison.OrdinalIgnoreCase))
            {
                sb.Append(part[..(eqIndex + 1)]);
                sb.Append("******");
            }
            else
            {
                sb.Append(part);
            }
        }

        return sb.ToString();
    }
}
