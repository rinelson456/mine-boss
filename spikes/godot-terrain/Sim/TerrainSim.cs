using System.Collections.Generic;

namespace GodotTerrain.Sim;

// Fixed-tick driver (ARC-02): commands queued between ticks are applied in arrival
// order on the next tick, independent of frame rate.
public sealed class TerrainSim
{
    public const int TicksPerSecond = 10;

    private readonly TerrainGrid _grid;
    private readonly Queue<ITerrainCommand> _pending = new();
    private readonly List<CellRect> _changed = new();

    public TerrainSim(TerrainGrid grid) => _grid = grid;

    public IReadOnlyTerrain Terrain => _grid;
    public long Tick { get; private set; }

    public void Enqueue(ITerrainCommand command) => _pending.Enqueue(command);

    /// Advances one tick and returns the regions that changed. The list is reused next tick.
    public IReadOnlyList<CellRect> Step()
    {
        _changed.Clear();
        while (_pending.TryDequeue(out var command))
        {
            var rect = command.Apply(_grid);
            if (!rect.IsEmpty) _changed.Add(rect);
        }
        Tick++;
        return _changed;
    }
}
