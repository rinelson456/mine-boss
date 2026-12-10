using System;

namespace GodotTerrain.Sim;

// Mutable sim state. Only Simulation holds an instance and only commands receive it,
// so the view has no path to write state (CLAUDE.md rules 1 and 3).
public sealed class SimState
{
    public TerrainGrid Terrain { get; init; } = null!;
    public WaterSystem Water { get; init; } = null!;
    public int WaterStepsPerTick { get; set; } = 1;
}

// Player actions reach the sim only as queued commands (ARC-04), so replays and
// future undo/multiplayer have a single entry point.
public interface ISimCommand
{
    /// Returns the terrain cells changed, or CellRect.Empty.
    CellRect Apply(SimState state);
}

public sealed record DigCommand(int X, int Z, int RadiusCells, int DepthCm) : ISimCommand
{
    public CellRect Apply(SimState state) => state.Terrain.Dig(X, Z, RadiusCells, DepthCm);
}

// Spike-only water speed (0 = paused). In the game, speed is global (TIM-02) and water may
// run on a reduced tick (ARC-08). A command because it changes results, so replays must see it.
public sealed record SetWaterSpeedCommand(int StepsPerTick) : ISimCommand
{
    public static readonly int[] Allowed = { 0, 1, 2, 4 };

    public CellRect Apply(SimState state)
    {
        if (Array.IndexOf(Allowed, StepsPerTick) < 0)
            throw new ArgumentOutOfRangeException(nameof(StepsPerTick), StepsPerTick, "Expected 0, 1, 2 or 4.");
        state.WaterStepsPerTick = StepsPerTick;
        return CellRect.Empty;
    }
}
