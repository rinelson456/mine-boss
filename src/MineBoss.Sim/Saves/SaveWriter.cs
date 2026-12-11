using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace MineBoss.Sim;

/// <summary>
/// Writes save payloads (ARC-07): little-endian integers, length-prefixed arrays and UTF-8 strings, nothing else.
/// No floats, no timestamps and no reflection, so the same state always gives the same bytes.
/// </summary>
public sealed class SaveWriter
{
    private readonly MemoryStream _stream = new();

    public void Write(int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        _stream.Write(bytes);
    }

    public void Write(long value)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
        _stream.Write(bytes);
    }

    public void Write(ulong value) => Write(unchecked((long)value));

    public void Write(bool value) => _stream.WriteByte(value ? (byte)1 : (byte)0);

    public void Write(string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        Write(bytes.Length);
        _stream.Write(bytes);
    }

    /// <summary>A length prefix, then every element.</summary>
    public void Write(ReadOnlySpan<int> values)
    {
        Write(values.Length);
        if (BitConverter.IsLittleEndian)
        {
            _stream.Write(MemoryMarshal.AsBytes(values)); // large arrays (terrain, water) in one copy
            return;
        }

        foreach (int value in values)
        {
            Write(value);
        }
    }

    public void Write(ReadOnlySpan<long> values)
    {
        Write(values.Length);
        foreach (long value in values)
        {
            Write(value);
        }
    }

    /// <summary>
    /// A named marker between parts of the payload. A reader that has drifted out of step fails at the
    /// next marker with a message naming the part, instead of reading garbage further on.
    /// </summary>
    public void Section(string name) => Write(name);

    public byte[] ToArray() => _stream.ToArray();
}
