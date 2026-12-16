using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace MiHome.Sdk.Crypto;

/// <summary>
/// Xiaomi MIoT RC4 stream cipher variant that discards the first 1024 keystream bytes.
/// </summary>
public sealed class Rc4Cipher
{
    private readonly byte[] _s = new byte[256];
    private int _i;
    private int _j;

    public Rc4Cipher(ReadOnlySpan<byte> key, bool drop1024 = true)
    {
        if (key.IsEmpty)
        {
            throw new ArgumentException("RC4 key must not be empty.", nameof(key));
        }

        for (var k = 0; k < 256; k++)
        {
            _s[k] = (byte)k;
        }

        var j = 0;
        for (var i = 0; i < 256; i++)
        {
            j = (j + _s[i] + key[i % key.Length]) & 0xFF;
            (_s[i], _s[j]) = (_s[j], _s[i]);
        }

        if (drop1024)
        {
            Span<byte> discard = stackalloc byte[1024];
            TransformInPlace(discard);
        }
    }

    public byte[] Transform(ReadOnlySpan<byte> input)
    {
        var output = input.ToArray();
        TransformInPlace(output);
        return output;
    }

    public void TransformInPlace(Span<byte> buffer)
    {
        for (var k = 0; k < buffer.Length; k++)
        {
            _i = (_i + 1) & 0xFF;
            _j = (_j + _s[_i]) & 0xFF;
            (_s[_i], _s[_j]) = (_s[_j], _s[_i]);
            var keyByte = _s[(_s[_i] + _s[_j]) & 0xFF];
            buffer[k] ^= keyByte;
        }
    }
}
