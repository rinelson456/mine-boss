using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

/// <summary>
/// ARC-07 and the milestone 2 exit test: save, reload, and get identical results. A run that saves at
/// tick N, loads and carries on must match an uninterrupted run hash for hash, every tick.
/// </summary>
public class SaveLoadTests
{
    private const int MineTicks = 700;
    private const int WalkerTicks = 800;

    // Deflate's end-of-block code (up to 15 bits) plus padding: at most 3 bytes, with one to spare.
    // .NET has the whole payload out before it reads these, so truncating them may go unnoticed.
    private const int DeflateTailBytes = 4;

    // Save points: the start, ticks with commands still pending, open dig orders (mid-dig, mid-pit), late.
    private static readonly long[] MineSavePoints = { 0, 5, 50, 57, 210, 650 };
    private static readonly long[] WalkerSavePoints = { 0, 10, 200, 301, 500 };

    // The same digging script as MineWorldDeterminismTests, built from whichever world is running it.
    private static readonly Dictionary<long, Func<MineWorld, ISimCommand>[]> MineScript = new()
    {
        [5] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(40, w.Terrain.CreekCenterZ(40), 2, 150, w.DebugDigger) },
        [50] = new Func<MineWorld, ISimCommand>[]
        {
            w => new DigCommand(40, w.Terrain.CreekCenterZ(40) - 4, 1, 400, w.DebugDigger),
            w => new DigCommand(40, w.Terrain.CreekCenterZ(40) - 6, 1, 400, w.DebugDigger),
        },
        [200] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(90, 20, 1, DigCommand.MaxDepthCm, w.DebugDigger) },
        [210] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(90, 20, 0, 100, w.DebugDigger) },
        [400] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(500, 0, 0, 10, w.DebugDigger) },
        [600] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(100, w.Terrain.CreekCenterZ(100), 4, 300, w.DebugDigger) },
    };

    private static readonly Dictionary<long, ISimCommand[]> WalkerScript = new()
    {
        [10] = new ISimCommand[] { new SetWalkerTargetCommand(new EntityId(1), 32, 32), new SetWalkerTargetCommand(new EntityId(2), 5, 60) },
        [200] = new ISimCommand[] { new HireWalkerCommand(30, 30), new HireWalkerCommand(70, 0) },
        [250] = new ISimCommand[] { new SetWalkerTargetCommand(new EntityId(13), 0, 63), new HireWalkerCommand(1, 1) },
        [300] = new ISimCommand[] { new DismissWalkerCommand(new EntityId(3)), new DismissWalkerCommand(new EntityId(50)) },
        [400] = new ISimCommand[] { new SetWalkerTargetCommand(new EntityId(1), 0, 0) },
        [777] = new ISimCommand[] { new DismissWalkerCommand(new EntityId(13)), new SetWalkerTargetCommand(new EntityId(14), 40, 20) },
    };

    // One uninterrupted run, saving (after enqueuing that tick's commands, so they are pending) at each save point.
    private static readonly Lazy<(ulong[] Hashes, Dictionary<long, byte[]> Saves)> MineReference = new(() =>
    {
        MineWorld world = MineWorlds.Flowing();
        var saves = new Dictionary<long, byte[]>();
        var hashes = new ulong[MineTicks];
        for (int i = 0; i < MineTicks; i++)
        {
            EnqueueMineScript(world);
            if (MineSavePoints.Contains(world.Sim.Tick))
            {
                saves[world.Sim.Tick] = SaveBytes(world);
            }

            world.Sim.Step();
            hashes[i] = world.Sim.StateHash();
        }

        return (hashes, saves);
    });

    private static readonly Lazy<(ulong[] Hashes, Dictionary<long, byte[]> Saves)> WalkerReference = new(() =>
    {
        Simulation sim = TestWorlds.Create(1849);
        var saves = new Dictionary<long, byte[]>();
        var hashes = new ulong[WalkerTicks];
        for (int i = 0; i < WalkerTicks; i++)
        {
            EnqueueWalkerScript(sim);
            if (WalkerSavePoints.Contains(sim.Tick))
            {
                saves[sim.Tick] = SaveBytes(sim, TestWorlds.Commands);
            }

            sim.Step();
            hashes[i] = sim.StateHash();
        }

        return (hashes, saves);
    });

    public static IEnumerable<object[]> MineSavePointData => MineSavePoints.Select(n => new object[] { n });

    public static IEnumerable<object[]> WalkerSavePointData => WalkerSavePoints.Select(n => new object[] { n });

    [Theory]
    [MemberData(nameof(MineSavePointData))]
    public void MineWorldLoadedAtTickNMatchesUninterruptedRunEveryTick(long saveTick)
    {
        (ulong[] reference, Dictionary<long, byte[]> saves) = MineReference.Value;
        MineWorld loaded = LoadMine(saves[saveTick]);
        Assert.Equal(saveTick, loaded.Sim.Tick);

        bool first = true;
        while (loaded.Sim.Tick < MineTicks)
        {
            if (!first)
            {
                EnqueueMineScript(loaded); // the save tick's commands came back pending from the save
            }

            first = false;
            long tick = loaded.Sim.Tick;
            loaded.Sim.Step();
            ulong hash = loaded.Sim.StateHash();
            Assert.True(hash == reference[tick], $"Loaded at {saveTick}: diverged at tick {tick}: {hash:X16} vs {reference[tick]:X16}");
        }

        Assert.True(loaded.WaterSystem().GroundMatchesTerrain());
    }

    [Theory]
    [MemberData(nameof(WalkerSavePointData))]
    public void WalkerWorldLoadedAtTickNMatchesUninterruptedRunEveryTick(long saveTick)
    {
        (ulong[] reference, Dictionary<long, byte[]> saves) = WalkerReference.Value;
        Simulation loaded = LoadWalkers(saves[saveTick]);

        bool first = true;
        while (loaded.Tick < WalkerTicks)
        {
            if (!first)
            {
                EnqueueWalkerScript(loaded);
            }

            first = false;
            long tick = loaded.Tick;
            loaded.Step();
            ulong hash = loaded.StateHash();
            Assert.True(hash == reference[tick], $"Loaded at {saveTick}: diverged at tick {tick}: {hash:X16} vs {reference[tick]:X16}");
        }
    }

    [Fact]
    public void ReferenceRunSavesWhileDiggingAndMatchesARunThatNeverSaves()
    {
        // Saving must only read state; and the save points must really land on pending commands and open orders.
        MineWorld world = MineWorlds.Flowing();
        for (int i = 0; i < MineTicks; i++)
        {
            EnqueueMineScript(world);
            world.Sim.Step();
        }

        Assert.Equal(MineReference.Value.Hashes[^1], world.Sim.StateHash());

        MineWorld atFifty = LoadMine(MineReference.Value.Saves[50]);
        Assert.Equal(2, atFifty.Sim.PendingCommandCount);
        Assert.True(atFifty.OpenDigOrders() > 0);
        Assert.True(LoadMine(MineReference.Value.Saves[210]).OpenDigOrders() > 0);
    }

    [Fact]
    public void PendingCommandsKeepTheirTickSequenceAndResult()
    {
        MineWorld original = MineWorlds.Dry();
        original.Step(3);
        original.Sim.Enqueue(new DigCommand(20, 20, 1, 50, original.DebugDigger));
        original.Sim.Enqueue(new DigCommand(500, 500, 0, 50, original.DebugDigger)); // off the map: rejected

        MineWorld loaded = LoadMine(SaveBytes(original), MineWorlds.NoWarmUpContent);
        Assert.Equal(2, loaded.Sim.PendingCommandCount);
        Assert.Equal(original.DebugDigger, loaded.DebugDigger);

        original.Sim.Step();
        loaded.Sim.Step();
        Assert.Equal(original.Sim.StateHash(), loaded.Sim.StateHash());
        Assert.Equal(
            original.Sim.CommandLog.Select(r => (r.Tick, r.Sequence, r.Command, r.Result)),
            loaded.Sim.CommandLog.Select(r => (r.Tick, r.Sequence, r.Command, r.Result)));
        Assert.Equal(new[] { true, false }, loaded.Sim.CommandLog.Select(r => r.Result.Applied));

        // The sequence counter was saved too, so the next command gets the same number in both.
        Assert.Equal(
            original.Sim.Enqueue(new DigCommand(30, 30, 0, 10, original.DebugDigger)),
            loaded.Sim.Enqueue(new DigCommand(30, 30, 0, 10, loaded.DebugDigger)));
    }

    [Fact]
    public void LoadedGameStartsWithAnEmptyCommandLog()
    {
        MineWorld original = MineWorlds.Dry();
        original.Sim.Enqueue(new DigCommand(20, 20, 0, 10, original.DebugDigger));
        original.Step(2);
        Assert.NotEmpty(original.Sim.CommandLog);
        Assert.Empty(LoadMine(SaveBytes(original), MineWorlds.NoWarmUpContent).Sim.CommandLog);
    }

    [Fact]
    public void SaveLoadSaveGivesTheSameUncompressedPayload()
    {
        // Compared before compression: Deflate output may change between .NET versions, the payload must not.
        byte[] saved = MineReference.Value.Saves[57];
        byte[] payload = SaveGame.ReadPayload(new MemoryStream(saved), TestContent.Real);
        MineWorld loaded = LoadMine(saved);
        Assert.Equal(payload, SaveGame.CapturePayload(loaded.Sim, MineWorld.Commands));

        byte[] walkerSaved = WalkerReference.Value.Saves[200];
        Assert.Equal(
            SaveGame.ReadPayload(new MemoryStream(walkerSaved), TestContent.Real),
            SaveGame.CapturePayload(LoadWalkers(walkerSaved), TestWorlds.Commands));
    }

    [Fact]
    public void LoadedWorldHasTheSameTerrainAndWater()
    {
        MineWorld original = MineWorlds.Flowing();
        original.Sim.Enqueue(new DigCommand(60, 30, 2, 120, original.DebugDigger));
        original.Step(40);
        MineWorld loaded = LoadMine(SaveBytes(original));

        Assert.Equal(original.Sim.StateHash(), loaded.Sim.StateHash());
        for (int z = 0; z < original.Terrain.Depth; z++)
        {
            for (int x = 0; x < original.Terrain.Width; x++)
            {
                Assert.Equal(original.Terrain.SurfaceHeightCm(x, z), loaded.Terrain.SurfaceHeightCm(x, z));
                Assert.Equal(original.Water.DepthMm(x, z), loaded.Water.DepthMm(x, z));
            }

            Assert.Equal(original.Terrain.CreekCenterZ(0), loaded.Terrain.CreekCenterZ(0));
        }

        Assert.Equal(original.WaterSystem().SourceCells, loaded.WaterSystem().SourceCells);
        Assert.Equal(original.Water.AddedMm, loaded.Water.AddedMm);
        Assert.Equal(original.Terrain.RemovedVolumeCm3(0), loaded.Terrain.RemovedVolumeCm3(0));
        Assert.Equal(TimeSpan.Zero, loaded.WarmUpTime);
    }

    [Fact]
    public void MismatchedContentIsRefusedWithAClearMessage()
    {
        byte[] saved = SaveBytes(MineWorlds.Dry()); // made with warm-up 0, so a different fingerprint
        SaveLoadException error = Assert.Throws<SaveLoadException>(() => LoadMine(saved, TestContent.Real));
        Assert.Contains("different game content", error.Message);
        Assert.Contains(MineWorlds.NoWarmUpContent.Fingerprint.ToString("X16"), error.Message);
        Assert.Contains(TestContent.Real.Fingerprint.ToString("X16"), error.Message);
    }

    [Fact]
    public void SaveFromANewerVersionIsRefused()
    {
        byte[] saved = WithVersion(WalkerReference.Value.Saves[0], 99);
        SaveLoadException error = Assert.Throws<SaveLoadException>(() => LoadWalkers(saved));
        Assert.Contains("newer version", error.Message);
        Assert.Contains("99", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void SaveFormatVersionBelowOneIsRefused(int version)
    {
        byte[] saved = WithVersion(WalkerReference.Value.Saves[0], version);
        Assert.Contains("no longer supported", Assert.Throws<SaveLoadException>(() => LoadWalkers(saved)).Message);
    }

    [Fact]
    public void OlderVersionWithoutAMigrationIsRefused()
    {
        byte[] oldSave = SaveBytes(TestWorlds.Create(1849), TestWorlds.Commands, new SaveFormat(1, new Dictionary<int, SaveMigration>()));
        var newer = new SaveFormat(2, new Dictionary<int, SaveMigration>());
        SaveLoadException error = Assert.Throws<SaveLoadException>(() => LoadWalkers(oldSave, newer));
        Assert.Contains("no longer supported", error.Message);
        Assert.Contains("from format 1 to 2", error.Message);
    }

    [Fact]
    public void MigrationHookUpgradesOlderPayloadsBeforeLoading()
    {
        Simulation original = TestWorlds.Create(1849);
        original.Step();
        byte[] oldSave = SaveBytes(original, TestWorlds.Commands, new SaveFormat(1, new Dictionary<int, SaveMigration>()));

        int calls = 0;
        var newer = new SaveFormat(2, new Dictionary<int, SaveMigration>
        {
            [1] = payload =>
            {
                calls++;
                return payload; // a real migration would rewrite the payload into format 2
            },
        });

        Simulation loaded = LoadWalkers(oldSave, newer);
        Assert.Equal(1, calls);
        Assert.Equal(original.StateHash(), loaded.StateHash());
    }

    [Fact]
    public void EmptyAndForeignFilesAreRefused()
    {
        Assert.Contains("isn't a Mine Boss save", Assert.Throws<SaveLoadException>(() => LoadWalkers(Array.Empty<byte>())).Message);
        byte[] zip = new byte[100];
        "PK\u0003\u0004"u8.CopyTo(zip);
        Assert.Contains("isn't a Mine Boss save", Assert.Throws<SaveLoadException>(() => LoadWalkers(zip)).Message);
    }

    [Fact]
    public void TruncatedFilesAreRefused()
    {
        byte[] saved = WalkerReference.Value.Saves[200];
        foreach (int length in new[] { 3, SaveGame.HeaderSize - 1, SaveGame.HeaderSize, SaveGame.HeaderSize + 5, saved.Length / 2, saved.Length - DeflateTailBytes - 1 })
        {
            Assert.Throws<SaveLoadException>(() => LoadWalkers(saved[..length]));
        }

        // Losing only the Deflate tail (end-of-block bits) either fails or loads the identical,
        // checksum-verified state. Never anything else.
        for (int cut = 1; cut <= DeflateTailBytes; cut++)
        {
            AssertRefusedOrIdentical(saved[..^cut], saved);
        }
    }

    [Fact]
    public void FlippedHeaderBytesAreRefused()
    {
        byte[] saved = MineReference.Value.Saves[57];
        for (int position = 0; position < SaveGame.HeaderSize; position++)
        {
            byte[] damaged = (byte[])saved.Clone();
            damaged[position] ^= 0x10;
            Exception? error = Record.Exception(() => LoadMine(damaged));
            Assert.True(error is SaveLoadException, $"Flipping header byte {position} gave {error?.GetType().Name ?? "no error"}");
        }
    }

    [Fact]
    public void FlippedPayloadBytesNeverLoadDifferentState()
    {
        // Deflate has slack: about 2% of single-byte flips (unused Huffman code lengths, end-of-block padding)
        // still decode to the identical payload. So the guarantee is not "every flip is refused" but "no flip
        // ever loads different state": the checksum over the uncompressed payload enforces that.
        byte[] saved = MineReference.Value.Saves[57];
        int step = Math.Max(1, (saved.Length - SaveGame.HeaderSize) / 400);
        int tried = 0;
        int refused = 0;
        for (int position = SaveGame.HeaderSize; position < saved.Length; position += step)
        {
            byte[] damaged = (byte[])saved.Clone();
            damaged[position] ^= 0x10;
            tried++;
            if (AssertRefusedOrIdentical(damaged, saved))
            {
                refused++;
            }
        }

        // Guards against checks that quietly stopped running.
        Assert.True(refused * 10 >= tried * 9, $"Only {refused} of {tried} damaged files were refused.");
    }

    /// <summary>True if refused; otherwise asserts the payload that came out is exactly the original.</summary>
    private static bool AssertRefusedOrIdentical(byte[] damaged, byte[] original)
    {
        byte[] expected = SaveGame.ReadPayload(new MemoryStream(original), TestContent.Real);
        byte[]? payload = null;
        Exception? error = Record.Exception(() => payload = SaveGame.ReadPayload(new MemoryStream(damaged), TestContent.Real));
        Assert.True(error is null or SaveLoadException, $"Got {error?.GetType().Name}");
        if (error is null)
        {
            Assert.Equal(expected, payload);
        }

        return error is not null;
    }

    [Fact]
    public void ChecksumCatchesPayloadDamageThatStillDecompresses()
    {
        // Rebuild a file around a damaged payload with the original checksum: only the checksum can tell.
        byte[] saved = WalkerReference.Value.Saves[200];
        byte[] payload = SaveGame.ReadPayload(new MemoryStream(saved), TestContent.Real);
        payload[payload.Length / 2] ^= 1;
        var file = new MemoryStream();
        file.Write(saved, 0, SaveGame.HeaderSize);
        using (var deflate = new System.IO.Compression.DeflateStream(file, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
        {
            deflate.Write(payload);
        }

        Assert.Contains("checksum", Assert.Throws<SaveLoadException>(() => LoadWalkers(file.ToArray())).Message);
    }

    [Fact]
    public void SaveIntoADifferentWorldIsRefused()
    {
        byte[] walkers = WalkerReference.Value.Saves[10];
        Assert.Contains("component types", Assert.Throws<SaveLoadException>(() => LoadMine(walkers)).Message);
    }

    [Fact]
    public void UnknownPendingCommandIsRefusedOnLoad()
    {
        byte[] saved = WalkerReference.Value.Saves[10]; // two set_walker_target commands pending
        var noCodecs = new CommandCodecs();
        SaveLoadException error = Assert.Throws<SaveLoadException>(() =>
            SaveGame.Load(new MemoryStream(saved), TestContent.Real, noCodecs, seed => TestWorlds.CreateEmpty(seed, TestContent.Real)));
        Assert.Contains("set_walker_target", error.Message);
    }

    [Fact]
    public void SavingACommandWithNoCodecIsAProgrammingError()
    {
        var sim = new Simulation(1, TestContent.Real);
        sim.AddSystem(new ProbeSystem("probe", new List<string>()));
        sim.Enqueue(new SetProbeCommand("probe", 1, new List<string>()));
        Assert.Throws<InvalidOperationException>(() => SaveGame.CapturePayload(sim, new CommandCodecs()));
    }

    [Fact]
    public void SavingDuringATickIsRefused()
    {
        var sim = new Simulation(1, TestContent.Real);
        var probe = new ProbeSystem("probe", new List<string>());
        Exception? error = null;
        probe.OnStep = _ => error = Record.Exception(() => SaveGame.CapturePayload(sim, new CommandCodecs()));
        sim.AddSystem(probe);
        sim.Step();
        Assert.IsType<InvalidOperationException>(error);
    }

    [Fact]
    public void SystemStateIsSaved()
    {
        var sim = new Simulation(7, TestContent.Real);
        sim.AddSystem(new ProbeSystem("probe", new List<string>()) { Value = 42 });
        sim.Step();
        var file = new MemoryStream();
        SaveGame.Save(sim, new CommandCodecs(), file);

        Simulation loaded = SaveGame.Load(new MemoryStream(file.ToArray()), TestContent.Real, new CommandCodecs(), seed =>
        {
            var empty = new Simulation(seed, TestContent.Real);
            empty.AddSystem(new ProbeSystem("probe", new List<string>()));
            return empty;
        });

        Assert.Equal(42, ((ProbeSystem)loaded.World.Systems[0]).Value);
        Assert.Equal(sim.StateHash(), loaded.StateHash());
    }

    private static void EnqueueMineScript(MineWorld world)
    {
        if (MineScript.TryGetValue(world.Sim.Tick, out Func<MineWorld, ISimCommand>[]? commands))
        {
            foreach (Func<MineWorld, ISimCommand> make in commands)
            {
                world.Sim.Enqueue(make(world));
            }
        }
    }

    private static void EnqueueWalkerScript(Simulation sim)
    {
        if (WalkerScript.TryGetValue(sim.Tick, out ISimCommand[]? commands))
        {
            foreach (ISimCommand command in commands)
            {
                sim.Enqueue(command);
            }
        }
    }

    private static byte[] SaveBytes(MineWorld world)
    {
        var stream = new MemoryStream();
        world.Save(stream);
        return stream.ToArray();
    }

    private static byte[] SaveBytes(Simulation sim, CommandCodecs codecs, SaveFormat? format = null)
    {
        var stream = new MemoryStream();
        SaveGame.Save(sim, codecs, stream, format);
        return stream.ToArray();
    }

    private static MineWorld LoadMine(byte[] saved, GameContent? content = null) =>
        MineWorld.Load(new MemoryStream(saved), content ?? TestContent.Real);

    private static Simulation LoadWalkers(byte[] saved, SaveFormat? format = null) =>
        SaveGame.Load(new MemoryStream(saved), TestContent.Real, TestWorlds.Commands, seed => TestWorlds.CreateEmpty(seed, TestContent.Real), format);

    private static byte[] WithVersion(byte[] saved, int version)
    {
        byte[] copy = (byte[])saved.Clone();
        BitConverter.GetBytes(version).CopyTo(copy, 4); // header offset 4: save-format version
        return copy;
    }
}
