using System.Collections.Generic;

namespace GodotTerrain.Sim;

// Fixed-tick driver (ARC-02): commands queued between ticks are applied in arrival
// order at the start of the next tick, then water runs. Independent of frame rate.
public sealed class Simulation
{
    public const int TicksPerSecond = 10;

    private readonly SimState _state;
    private readonly Queue<ISimCommand> _pending = new();
    private readonly List<CellRect> _changed = new();

    public Simulation(TerrainGrid terrain, WaterSystem water) =>
        _state = new SimState { Terrain = terrain, Water = water };

    /// The spike map: a creek valley with the creek's water entering at x = 0.
    public static Simulation CreateCreekValley(int size, ulong seed)
    {
        var terrain = TerrainGenerator.Generate(size, size, seed);
        int creekZ = TerrainGenerator.CreekCenterZ(0, size, seed);
        var sources = new List<int>();
        for (int dz = -TerrainGenerator.ChannelHalfWidth; dz <= TerrainGenerator.ChannelHalfWidth; dz++)
            sources.Add((creekZ + dz) * size);
        return new Simulation(terrain, new WaterSystem(terrain, sources));
    }

    public IReadOnlyTerrain Terrain => _state.Terrain;
    public IReadOnlyWater Water => _state.Water;
    public int WaterStepsPerTick => _state.WaterStepsPerTick;
    public long Tick { get; private set; }

    public void Enqueue(ISimCommand command) => _pending.Enqueue(command);

    /// Advances one tick and returns the terrain regions that changed. The list is reused next tick.
    public IReadOnlyList<CellRect> Step()
    {
        var changed = ApplyCommands();
        RunWaterAndAdvance();
        return changed;
    }

    // Step() split into its two phases so the view can time each one without the sim reading
    // a clock. Callers must call both, in this order, once per tick.
    public IReadOnlyList<CellRect> ApplyCommands()
    {
        _changed.Clear();
        while (_pending.TryDequeue(out var command))
        {
            var rect = command.Apply(_state);
            if (rect.IsEmpty) continue;
            _changed.Add(rect);
            // The single place terrain changes reach water, so its ground cache never goes stale.
            _state.Water.RefreshGround(_state.Terrain, rect);
        }
        return _changed;
    }

    public void RunWaterAndAdvance()
    {
        for (int i = 0; i < _state.WaterStepsPerTick; i++)
            _state.Water.Step();
        Tick++;
    }

    /// Determinism check guard: the water's ground cache must match the terrain.
    public bool WaterGroundInSync() => _state.Water.GroundMatches(_state.Terrain);

    public ulong StateHash()
    {
        var hasher = new StateHasher();
        hasher.Add(Tick);
        hasher.Add(_state.WaterStepsPerTick);
        _state.Terrain.AppendHash(hasher);
        _state.Water.AppendHash(hasher);
        return hasher.Value;
    }
}
