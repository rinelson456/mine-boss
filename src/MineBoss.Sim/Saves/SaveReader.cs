using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace MineBoss.Sim;

/// <summary>
/// Reads what <see cref="SaveWriter"/> wrote. Every read is bounds-checked and fails with a
/// <see cref="SaveLoadException"/>, never an index or allocation error, whatever the bytes are.
/// </summary>
public sealed class SaveReader
{
    private readonly byte[] _data;
    private int _position;

    public SaveReader(byte[] data)
    {
        _data = data;
    }

    public bool AtEnd => _position == _data.Length;

    public int ReadInt() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    public long ReadLong() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));

    public ulong ReadULong() => unchecked((ulong)ReadLong());

    public bool ReadBool()
    {
        byte value = Take(1)[0];
        return value switch
        {
            0 => false,
            1 => true,
            _ => throw Corrupt($"expected a true/false byte, found {value}"),
        };
    }

    public string ReadString()
    {
        int length = ReadLength(1);
        return Encoding.UTF8.GetString(Take(length));
    }

    /// <summary>Reads an int array into an existing buffer; the saved length must match it exactly.</summary>
    public void ReadInto(Span<int> destination, string what)
    {
        int length = ReadLength(4);
        if (length != destination.Length)
        {
            throw Corrupt($"{what} has {length} values, expected {destination.Length}");
        }

        ReadOnlySpan<byte> bytes = Take(length * 4);
        if (BitConverter.IsLittleEndian)
        {
            MemoryMarshal.Cast<byte, int>(bytes).CopyTo(destination);
            return;
        }

        for (int i = 0; i < length; i++)
        {
            destination[i] = BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(i * 4, 4));
        }
    }

    public void ReadInto(Span<long> destination, string what)
    {
        int length = ReadLength(8);
        if (length != destination.Length)
        {
            throw Corrupt($"{what} has {length} values, expected {destination.Length}");
        }

        for (int i = 0; i < length; i++)
        {
            destination[i] = ReadLong();
        }
    }

    public int[] ReadIntArray()
    {
        int length = ReadLength(4);
        var values = new int[length];
        ReadOnlySpan<byte> bytes = Take(length * 4);
        for (int i = 0; i < length; i++)
        {
            values[i] = BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(i * 4, 4));
        }

        return values;
    }

    /// <summary>Reads a count that the remaining bytes could actually hold, so a bad count can't trigger a huge allocation.</summary>
    public int ReadCount(int minBytesEach = 1) => ReadLength(minBytesEach);

    public void ExpectSection(string name)
    {
        int start = _position;
        string found;
        try
        {
            found = ReadString();
        }
        catch (SaveLoadException)
        {
            _position = start;
            throw Corrupt($"expected the '{name}' section");
        }

        if (found != name)
        {
            throw Corrupt($"expected the '{name}' section, found '{Shorten(found)}'");
        }
    }

    public static SaveLoadException Corrupt(string detail) => new($"The save file is damaged ({detail}).");

    private int ReadLength(int minBytesEach)
    {
        int length = ReadInt();
        if (length < 0 || (long)length * minBytesEach > _data.Length - _position)
        {
            throw Corrupt($"length {length} at byte {_position - 4} doesn't fit in the file");
        }

        return length;
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count > _data.Length - _position)
        {
            throw Corrupt("it ends early");
        }

        var span = new ReadOnlySpan<byte>(_data, _position, count);
        _position += count;
        return span;
    }

    private static string Shorten(string text) => text.Length <= 40 ? text : text[..40] + "...";
}
