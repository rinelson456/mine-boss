using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace MineBoss.Game.View;

public enum ProfileSection
{
    SimTick,        // sim: whole ticks (commands, digging, water)
    TerrainMesh,    // view: terrain chunk rebuilds after a dig
    WaterTick,      // view: per-tick water snapshot and deciding which chunks animate
    WaterMesh,      // view: per-frame water chunk rebuilds
    Picking,        // view: mouse-ray march over the height grid (stands in for collision)
    Hud,
    Overlay,        // view: debug overlay (dig order outlines, heatmap texture, state hash)
}

// Per-frame timings of the dig path, collected in windows so runs can be compared.
// View-side only: the sim never reads a clock (CLAUDE.md rule 2).
public static class FrameProfiler
{
    public const double FrameBudgetMs = 16.7; // 60 fps
    private static readonly int Count = Enum.GetValues<ProfileSection>().Length;
    private static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;

    private static readonly long[] FrameTicks = new long[Count];
    private static readonly double[] SumMs = new double[Count];
    private static readonly double[] MaxMs = new double[Count];
    private static readonly List<double> FrameMs = new();
    private static readonly double[] WorstFrameSectionsMs = new double[Count];
    private static double _worstFrameMs;
    private static int _gcAtWindowStart = GC.CollectionCount(0);
    private static TimeSpan _gcPauseAtWindowStart = GC.GetTotalPauseDuration();
    private static int _gcAtFrameStart = GC.CollectionCount(0);
    private static int _overBudgetWithGc;
    private static bool _worstFrameHadGc;

    private static readonly long[] FrameBytes = new long[Count];
    private static readonly long[] SumBytes = new long[Count];
    private static long _bytesAtFrameStart = GC.GetAllocatedBytesForCurrentThread();
    private static long _totalBytes;
    private static int _gen1AtWindowStart = GC.CollectionCount(1), _gen2AtWindowStart = GC.CollectionCount(2);

    public static Scope Measure(ProfileSection section) =>
        new(section, Stopwatch.GetTimestamp(), GC.GetAllocatedBytesForCurrentThread());

    public readonly struct Scope : IDisposable
    {
        private readonly ProfileSection _section;
        private readonly long _start;
        private readonly long _startBytes;

        public Scope(ProfileSection section, long start, long startBytes) =>
            (_section, _start, _startBytes) = (section, start, startBytes);

        public void Dispose()
        {
            FrameTicks[(int)_section] += Stopwatch.GetTimestamp() - _start;
            FrameBytes[(int)_section] += GC.GetAllocatedBytesForCurrentThread() - _startBytes;
        }
    }

    /// Off in normal play: recording grows a list every frame, which would itself make garbage.
    public static bool Recording { get; set; }

    /// Closes the current frame: frameMs is the whole frame, including rendering.
    public static void EndFrame(double frameMs)
    {
        if (!Recording)
        {
            Array.Clear(FrameTicks);
            Array.Clear(FrameBytes);
            return;
        }

        int gcNow = GC.CollectionCount(0);
        bool hadGc = gcNow != _gcAtFrameStart;
        _gcAtFrameStart = gcNow;
        if (hadGc && frameMs > FrameBudgetMs) _overBudgetWithGc++;

        bool worst = frameMs > _worstFrameMs;
        if (worst)
        {
            _worstFrameMs = frameMs;
            _worstFrameHadGc = hadGc;
        }
        for (int i = 0; i < Count; i++)
        {
            double ms = FrameTicks[i] * TicksToMs;
            SumMs[i] += ms;
            MaxMs[i] = Math.Max(MaxMs[i], ms);
            if (worst) WorstFrameSectionsMs[i] = ms;
            FrameTicks[i] = 0;
            SumBytes[i] += FrameBytes[i];
            FrameBytes[i] = 0;
        }
        FrameMs.Add(frameMs);
        long bytesNow = GC.GetAllocatedBytesForCurrentThread();
        _totalBytes += bytesNow - _bytesAtFrameStart;
        _bytesAtFrameStart = bytesNow;
    }

    public static void ResetWindow()
    {
        Array.Clear(SumMs);
        Array.Clear(MaxMs);
        Array.Clear(WorstFrameSectionsMs);
        _worstFrameMs = 0;
        FrameMs.Clear();
        _gcAtWindowStart = GC.CollectionCount(0);
        _gcPauseAtWindowStart = GC.GetTotalPauseDuration();
        _overBudgetWithGc = 0;
        _worstFrameHadGc = false;
        Array.Clear(SumBytes);
        _totalBytes = 0;
        _gen1AtWindowStart = GC.CollectionCount(1);
        _gen2AtWindowStart = GC.CollectionCount(2);
    }

    public static string Report(string label)
    {
        var sb = new StringBuilder();
        int frames = Math.Max(FrameMs.Count, 1);
        var sorted = new List<double>(FrameMs);
        sorted.Sort();
        double p99 = sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, sorted.Count * 99 / 100)];
        double max = sorted.Count == 0 ? 0 : sorted[^1];
        int over = sorted.FindAll(ms => ms > FrameBudgetMs).Count;
        double avg = 0;
        foreach (double ms in sorted) avg += ms;
        avg /= frames;

        sb.AppendLine($"[{label}] {FrameMs.Count} frames: frame avg {avg:0.00} ms, p99 {p99:0.00} ms, " +
                      $"max {max:0.00} ms, over {FrameBudgetMs:0.0} ms: {over}, " +
                      $"gen0 GCs: {GC.CollectionCount(0) - _gcAtWindowStart} " +
                      $"(total pause {(GC.GetTotalPauseDuration() - _gcPauseAtWindowStart).TotalMilliseconds:0.0} ms; " +
                      $"over-budget frames with a GC: {_overBudgetWithGc}; worst frame had GC: {_worstFrameHadGc})");
        sb.AppendLine($"  allocated on main thread: {_totalBytes / frames / 1024.0:0.0} KB/frame; " +
                      $"gen1 GCs {GC.CollectionCount(1) - _gen1AtWindowStart}, gen2 GCs {GC.CollectionCount(2) - _gen2AtWindowStart}");
        sb.AppendLine("  section          avg/frame   max/frame   in worst frame   alloc/frame");
        for (int i = 0; i < Count; i++)
            sb.AppendLine($"  {(ProfileSection)i,-15} {SumMs[i] / frames,8:0.000} ms {MaxMs[i],8:0.000} ms {WorstFrameSectionsMs[i],8:0.000} ms {SumBytes[i] / frames / 1024.0,9:0.0} KB");
        sb.Append("  Collision       n/a: no collision; picking ray-marches the height grid");
        return sb.ToString();
    }
}
