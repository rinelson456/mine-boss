using System;
using System.Collections.Generic;
using System.Text;

namespace GodotTerrain.Sim;

// Runs the same scripted session twice from the same seed and compares state hashes
// (ARC-03, CLAUDE.md determinism test). The script doubles as the WAT-01 exit test:
// let the creek fill, dig a trench off its bank, and report whether water followed.
public static class DeterminismCheck
{
    public const int MapSize = 128;
    public const ulong Seed = 1849;

    public sealed record Result(bool Passed, ulong HashA, ulong HashB, string Report);

    public static Result Run()
    {
        var (hashA, report) = RunScript();
        var (hashB, _) = RunScript();
        return new Result(hashA == hashB, hashA, hashB, report);
    }

    private static (ulong Hash, string Report) RunScript()
    {
        var sim = Simulation.CreateCreekValley(MapSize, Seed);
        var report = new StringBuilder();

        // Let the creek fill from the source and reach the drain, faster at 4x.
        sim.Enqueue(new SetWaterSpeedCommand(4));
        RunTicks(sim, 400);
        AppendWaterLine(report, sim, "creek filled");

        // Dig a diversion ditch, one pass at a time the way a player holding the mouse would.
        // It must run downstream: a trench straight up the valley side only fills until its
        // floor rises above the creek's water level.
        const int passes = 8, depthPerPassCm = 50;
        var ditch = DitchPath();
        int wetBefore = 0;
        foreach (var (x, z) in ditch)
            if (sim.Water.DepthMm(x, z) > 5) wetBefore++;
        report.AppendLine($"  ditch route wet before digging (control): {wetBefore} of {ditch.Count} cells");

        for (int pass = 0; pass < passes; pass++)
        foreach (var (x, z) in ditch)
        {
            sim.Enqueue(new DigCommand(x, z, 0, depthPerPassCm));
            RunTicks(sim, 1);
        }

        // Pausing and changing speed mid-run are part of what must replay identically.
        sim.Enqueue(new SetWaterSpeedCommand(0));
        RunTicks(sim, 20);
        sim.Enqueue(new SetWaterSpeedCommand(2));
        RunTicks(sim, 300);
        AppendWaterLine(report, sim, "after ditch");

        int wet = 0;
        report.Append("  ditch water depth mm, from the creek outward:");
        for (int i = 0; i < ditch.Count; i++)
        {
            int d = sim.Water.DepthMm(ditch[i].X, ditch[i].Z);
            if (d > 5) wet++;
            report.Append(i % 12 == 0 ? "\n    " : " ").Append(d);
        }
        report.AppendLine();
        report.AppendLine($"  ditch wet (>5 mm): {wet} of {ditch.Count} cells");

        long accounted = sim.Water.AddedMm - sim.Water.DrainedMm - sim.Water.TotalMm;
        report.AppendLine($"  water conservation error: {accounted} mm (must be 0)");
        if (accounted != 0) throw new InvalidOperationException("Water was created or destroyed.");

        bool groundInSync = sim.WaterGroundInSync();
        report.AppendLine($"  water ground cache matches terrain: {(groundInSync ? "yes" : "NO")}");
        if (!groundInSync) throw new InvalidOperationException("Water ground cache is stale.");

        return (sim.StateHash(), report.ToString());
    }

    // A cut through the bank at x = 40, then a ditch that tracks the creek downstream about
    // 5 cells from its centre line, stepping sideways where the creek meanders so the
    // ditch stays 4-connected (water only flows between edge neighbours).
    internal static List<(int X, int Z)> DitchPath()
    {
        const int startX = 40, endX = 60, offset = 5;
        int startCreekZ = TerrainGenerator.CreekCenterZ(startX, MapSize, Seed);
        int side = startCreekZ < MapSize / 2 ? 1 : -1;

        var cells = new List<(int X, int Z)>();
        for (int d = TerrainGenerator.ChannelHalfWidth + 1; d <= offset; d++)
            cells.Add((startX, startCreekZ + side * d));

        int previousZ = startCreekZ + side * offset;
        for (int x = startX + 1; x <= endX; x++)
        {
            int z = TerrainGenerator.CreekCenterZ(x, MapSize, Seed) + side * offset;
            int step = Math.Sign(z - previousZ);
            for (int zz = previousZ; zz != z; zz += step) cells.Add((x, zz));
            cells.Add((x, z));
            previousZ = z;
        }
        return cells;
    }

    private static void RunTicks(Simulation sim, int ticks)
    {
        for (int i = 0; i < ticks; i++) sim.Step();
    }

    private static void AppendWaterLine(StringBuilder report, Simulation sim, string label)
    {
        var w = sim.Water;
        int drainZ = TerrainGenerator.CreekCenterZ(MapSize - 1, MapSize, Seed);
        report.AppendLine($"  tick {sim.Tick} ({label}): on map {w.TotalMm / 1000.0:0.0} m³, " +
                          $"added {w.AddedMm / 1000.0:0.0} m³, drained {w.DrainedMm / 1000.0:0.0} m³, " +
                          $"creek depth at source {w.DepthMm(0, TerrainGenerator.CreekCenterZ(0, MapSize, Seed))} mm, " +
                          $"at drain {w.DepthMm(MapSize - 1, drainZ)} mm");
    }
}
