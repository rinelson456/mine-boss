using System.Buffers.Binary;
using System.IO.Compression;

namespace MineBoss.Sim;

/// <summary>
/// Saves and loads the whole simulation (ARC-07).
///
/// File layout, little-endian:
/// <code>
///   0  "MBSV"                      magic
///   4  int    save-format version  (SaveFormat)
///   8  int×3  content versions     (materials, terrain, water)
///  20  ulong  content fingerprint
///  28  int    payload length       (uncompressed)
///  32  ulong  payload checksum     (FNV-1a 64 of the uncompressed payload)
///  40  Deflate-compressed payload
/// </code>
/// The checksum covers the uncompressed payload, not the file bytes, because Deflate output can differ
/// between .NET versions while still decoding to the same payload.
///
/// The payload holds the state in the same order the state hash visits it: seed and tick, random
/// streams, entities and components, each system, then pending commands. Values a system can rebuild
/// from saved state (surface heights, the water's ground cache, scratch buffers) are not saved.
/// </summary>
public static class SaveGame
{
    public const int HeaderSize = 40;

    /// <summary>Far beyond any real save; stops a damaged length from asking for gigabytes.</summary>
    public const int MaxPayloadBytes = 256 * 1024 * 1024;

    private static ReadOnlySpan<byte> Magic => "MBSV"u8;

    /// <summary>Writes a save. Only between ticks: a half-run tick has no consistent state to save.</summary>
    public static void Save(Simulation sim, CommandCodecs codecs, Stream output, SaveFormat? format = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        format ??= SaveFormat.Current;
        byte[] payload = CapturePayload(sim, codecs);
        GameContent content = sim.World.Content;

        Span<byte> header = stackalloc byte[HeaderSize];
        Magic.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], format.Version);
        BinaryPrimitives.WriteInt32LittleEndian(header[8..], content.Versions.Materials);
        BinaryPrimitives.WriteInt32LittleEndian(header[12..], content.Versions.Terrain);
        BinaryPrimitives.WriteInt32LittleEndian(header[16..], content.Versions.Water);
        BinaryPrimitives.WriteUInt64LittleEndian(header[20..], content.Fingerprint);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], payload.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(header[32..], Checksum(payload));
        output.Write(header);

        using (var deflate = new DeflateStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            deflate.Write(payload);
        }

        output.Flush();
    }

    /// <summary>The uncompressed payload for the simulation as it stands. Same state, same bytes.</summary>
    public static byte[] CapturePayload(Simulation sim, CommandCodecs codecs)
    {
        ArgumentNullException.ThrowIfNull(sim);
        ArgumentNullException.ThrowIfNull(codecs);
        if (sim.IsStepping)
        {
            throw new InvalidOperationException("Can't save during a tick; save between ticks.");
        }

        SimWorld world = sim.World;
        var writer = new SaveWriter();
        writer.Section("simulation");
        writer.Write(world.Seed);
        writer.Write(world.Tick);

        writer.Section("random");
        world.Random.WriteState(writer);

        writer.Section("entities");
        world.Entities.WriteState(writer);

        writer.Section("systems");
        writer.Write(world.Systems.Count);
        foreach (ISimSystem system in world.Systems)
        {
            writer.Write(system.Name);
            system.WriteState(writer);
        }

        writer.Section("commands");
        sim.Queue.WriteState(writer, codecs);
        writer.Section("end");
        return writer.ToArray();
    }

    /// <summary>
    /// Loads a save. <paramref name="buildEmpty"/> makes a simulation with the same components and
    /// systems as the one saved, from the saved seed, but without generating anything or running a tick;
    /// every piece of state is then read over it.
    /// </summary>
    public static Simulation Load(
        Stream input,
        GameContent content,
        CommandCodecs codecs,
        Func<ulong, Simulation> buildEmpty,
        SaveFormat? format = null)
    {
        ArgumentNullException.ThrowIfNull(buildEmpty);
        byte[] payload = ReadPayload(input, content, format);
        return Restore(payload, content, codecs, buildEmpty);
    }

    /// <summary>Checks the header and checksum and returns the payload, upgraded to the current format.</summary>
    public static byte[] ReadPayload(Stream input, GameContent content, SaveFormat? format = null)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(content);
        format ??= SaveFormat.Current;

        Span<byte> header = stackalloc byte[HeaderSize];
        if (ReadFully(input, header) < HeaderSize || !header[..4].SequenceEqual(Magic))
        {
            throw new SaveLoadException("This isn't a Mine Boss save file, or it is empty.");
        }

        int version = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
        var savedVersions = new ContentVersions(
            BinaryPrimitives.ReadInt32LittleEndian(header[8..]),
            BinaryPrimitives.ReadInt32LittleEndian(header[12..]),
            BinaryPrimitives.ReadInt32LittleEndian(header[16..]));
        ulong savedFingerprint = BinaryPrimitives.ReadUInt64LittleEndian(header[20..]);
        int length = BinaryPrimitives.ReadInt32LittleEndian(header[28..]);
        ulong checksum = BinaryPrimitives.ReadUInt64LittleEndian(header[32..]);

        if (version > format.Version || version < 1)
        {
            // Let the format explain: newer than this build, or a version with no upgrade path.
            format.Upgrade(version, Array.Empty<byte>());
        }

        if (savedFingerprint != content.Fingerprint || savedVersions != content.Versions)
        {
            throw new SaveLoadException(
                "This save was made with different game content, so it would not play the same. " +
                $"Save: content {Describe(savedVersions)}, fingerprint {savedFingerprint:X16}. " +
                $"Current: content {Describe(content.Versions)}, fingerprint {content.Fingerprint:X16}.");
        }

        if (length <= 0 || length > MaxPayloadBytes)
        {
            throw SaveReader.Corrupt($"payload length {length} is impossible");
        }

        byte[] payload = Decompress(input, length);
        if (Checksum(payload) != checksum)
        {
            throw SaveReader.Corrupt("checksum mismatch");
        }

        return format.Upgrade(version, payload);
    }

    private static Simulation Restore(byte[] payload, GameContent content, CommandCodecs codecs, Func<ulong, Simulation> buildEmpty)
    {
        var reader = new SaveReader(payload);
        reader.ExpectSection("simulation");
        ulong seed = reader.ReadULong();
        long tick = reader.ReadLong();
        if (tick < 0)
        {
            throw SaveReader.Corrupt($"tick {tick}");
        }

        Simulation sim = buildEmpty(seed);
        SimWorld world = sim.World;
        if (world.Seed != seed || !ReferenceEquals(world.Content, content) || world.Tick != 0 || world.Entities.Count != 0)
        {
            throw new InvalidOperationException("buildEmpty must return a fresh simulation with the given seed and content and no entities.");
        }

        world.Tick = tick;

        reader.ExpectSection("random");
        world.Random.ReadState(reader);

        reader.ExpectSection("entities");
        world.Entities.ReadState(reader);

        reader.ExpectSection("systems");
        int systemCount = reader.ReadCount();
        if (systemCount != world.Systems.Count)
        {
            throw new SaveLoadException($"The save has {systemCount} systems; this version of the game has {world.Systems.Count}.");
        }

        // In system order, which is also dependency order: water rebuilds its ground cache from terrain loaded before it.
        foreach (ISimSystem system in world.Systems)
        {
            string name = reader.ReadString();
            if (name != system.Name)
            {
                throw new SaveLoadException($"The save has a '{name}' system where this version of the game has '{system.Name}'.");
            }

            system.ReadState(reader);
        }

        reader.ExpectSection("commands");
        sim.Queue.ReadState(reader, codecs, tick);
        reader.ExpectSection("end");
        if (!reader.AtEnd)
        {
            throw SaveReader.Corrupt("unexpected data after the end");
        }

        return sim;
    }

    private static byte[] Decompress(Stream input, int length)
    {
        var payload = new byte[length];
        try
        {
            using var deflate = new DeflateStream(input, CompressionMode.Decompress, leaveOpen: true);
            if (ReadFully(deflate, payload) < length)
            {
                throw SaveReader.Corrupt("it ends early");
            }

            if (deflate.ReadByte() != -1)
            {
                throw SaveReader.Corrupt("more data than its header says");
            }
        }
        catch (InvalidDataException e)
        {
            throw new SaveLoadException("The save file is damaged (compressed data is invalid).", e);
        }

        return payload;
    }

    private static int ReadFully(Stream stream, Span<byte> buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = stream.Read(buffer[total..]);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    private static ulong Checksum(byte[] payload)
    {
        var hasher = new StateHasher();
        hasher.AddBytes(payload);
        return hasher.Value;
    }

    private static string Describe(ContentVersions v) => $"materials v{v.Materials}, terrain v{v.Terrain}, water v{v.Water}";
}
