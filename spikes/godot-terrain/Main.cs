using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using GodotTerrain.Sim;
using GodotTerrain.View;

namespace GodotTerrain;

// Composition root: builds sim and view, then drives the fixed tick from frame time.
public partial class Main : Node3D
{
    private const string DeterminismFlag = "--determinism-check";
    private const string BenchmarkFlag = "--dig-benchmark";

    private Simulation _sim = null!;
    private TerrainView _terrainView = null!;
    private WaterView _waterView = null!;
    private TerrainHud _hud = null!;
    private double _tickAccumulator;

    public override void _Ready()
    {
        if (OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).Contains(DeterminismFlag))
        {
            RunDeterminismCheck();
            return;
        }

        _sim = Simulation.CreateCreekValley(DeterminismCheck.MapSize, DeterminismCheck.Seed);

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
        };
        AddChild(new WorldEnvironment { Environment = environment });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-50f, -35f, 0f),
            ShadowEnabled = true,
        });

        float extent = (DeterminismCheck.MapSize - 1) * TerrainChunk.CellSizeM;
        var camera = new OrbitCamera();
        AddChild(camera);
        camera.Setup(new Vector3(extent / 2, 10f, extent / 2), new Vector3(0, 10f, 0), new Vector3(extent, 10f, extent));
        camera.MakeCurrent();

        _terrainView = new TerrainView();
        AddChild(_terrainView);
        _terrainView.Setup(_sim, camera);

        _waterView = new WaterView();
        AddChild(_waterView);
        _waterView.Setup(_sim.Terrain, _sim.Water);

        _hud = new TerrainHud();
        AddChild(_hud);
        _hud.Setup();
        _hud.WaterSpeedRequested += steps => _sim.Enqueue(new SetWaterSpeedCommand(steps));

        if (OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).Contains(BenchmarkFlag))
            StartBenchmark();
    }

    public override void _Process(double delta)
    {
        if (_sim == null) return; // determinism check mode: no scene was built

        // Main processes before its children, so this runs at the start of each frame and
        // closes out the previous one, including its picking and rendering.
        long now = Stopwatch.GetTimestamp();
        if (_lastFrameStart != 0)
            FrameProfiler.EndFrame((now - _lastFrameStart) * 1000.0 / Stopwatch.Frequency);
        _lastFrameStart = now;

        if (_benchmark) AdvanceBenchmark(delta);

        // Cap catch-up after a hitch so a long frame cannot trigger a burst of ticks.
        _tickAccumulator += Math.Min(delta, 0.25);
        const double tickSeconds = 1.0 / Simulation.TicksPerSecond;
        while (_tickAccumulator >= tickSeconds)
        {
            _tickAccumulator -= tickSeconds;
            IReadOnlyList<CellRect> changed;
            using (FrameProfiler.Measure(ProfileSection.TerrainApply))
                changed = _sim.ApplyCommands();
            using (FrameProfiler.Measure(ProfileSection.WaterSim))
                _sim.RunWaterAndAdvance();
            using (FrameProfiler.Measure(ProfileSection.TerrainMesh))
                _terrainView.OnTerrainChanged(changed);
            using (FrameProfiler.Measure(ProfileSection.WaterTick))
                _waterView.OnTick(changed);
        }

        // Fraction of the way to the next tick, so water moves every frame, not 10 times a second.
        using (FrameProfiler.Measure(ProfileSection.WaterMesh))
            _waterView.Render((float)(_tickAccumulator / tickSeconds));

        using (FrameProfiler.Measure(ProfileSection.Hud))
            _hud.Refresh(_sim, _terrainView.Hovered, _terrainView.LastChunksRebuilt,
                _waterView.ActiveChunks, _terrainView.ChunkTotal, _terrainView.StrataColoring);
    }

    // --dig-benchmark: water at 4x; 3 s warm-up, 3 s idle measurement, 8 s holding dig on a
    // chunk-border cell beside the creek, then print both windows and quit.
    private const double WarmUpEnd = 3, IdleEnd = 6, DigEnd = 14;
    private bool _benchmark;
    private double _benchmarkTime;
    private long _lastFrameStart;
    private string _idleReport = "";

    private void StartBenchmark()
    {
        _benchmark = true;
        // Vsync would pin every frame to the monitor's refresh and hide the real cost.
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        _sim.Enqueue(new SetWaterSpeedCommand(4));
    }

    private void AdvanceBenchmark(double delta)
    {
        double before = _benchmarkTime;
        _benchmarkTime += delta;
        bool Crossed(double t) => before < t && _benchmarkTime >= t;

        if (Crossed(WarmUpEnd))
        {
            FrameProfiler.ResetWindow();
            FrameProfiler.Recording = true;
        }
        if (Crossed(IdleEnd))
        {
            _idleReport = FrameProfiler.Report("idle, water 4x");
            FrameProfiler.ResetWindow();
            const int x = 32; // on a chunk border, so each dig touches two chunks
            int z = TerrainGenerator.CreekCenterZ(x, DeterminismCheck.MapSize, DeterminismCheck.Seed) + 3;
            var cellWorld = new Vector3(x * TerrainChunk.CellSizeM, _sim.Terrain.SurfaceHeightCm(x, z) / 100f, z * TerrainChunk.CellSizeM);
            _terrainView.BeginScriptedHold(GetViewport().GetCamera3D().UnprojectPosition(cellWorld));
        }
        if (Crossed(DigEnd))
        {
            _terrainView.EndScriptedHold();
            GD.Print(_idleReport);
            GD.Print(FrameProfiler.Report("holding dig, water 4x"));
            GetTree().Quit();
        }
    }

    private void RunDeterminismCheck()
    {
        var result = DeterminismCheck.Run();
        GD.Print("Determinism check: scripted session run twice from seed ", DeterminismCheck.Seed);
        GD.Print(result.Report.TrimEnd());
        GD.Print($"  hash A {result.HashA:X16}");
        GD.Print($"  hash B {result.HashB:X16}");
        GD.Print(result.Passed ? "PASS" : "FAIL");
        GetTree().Quit(result.Passed ? 0 : 1);
    }
}
