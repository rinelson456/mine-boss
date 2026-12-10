using System;
using System.Linq;
using Godot;
using GodotTerrain.Sim;
using GodotTerrain.View;

namespace GodotTerrain;

// Composition root: builds sim and view, then drives the fixed tick from frame time.
public partial class Main : Node3D
{
    private const string DeterminismFlag = "--determinism-check";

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
    }

    public override void _Process(double delta)
    {
        if (_sim == null) return; // determinism check mode: no scene was built

        // Cap catch-up after a hitch so a long frame cannot trigger a burst of ticks.
        _tickAccumulator += Math.Min(delta, 0.25);
        const double tickSeconds = 1.0 / Simulation.TicksPerSecond;
        while (_tickAccumulator >= tickSeconds)
        {
            _tickAccumulator -= tickSeconds;
            var changed = _sim.Step();
            _terrainView.OnTerrainChanged(changed);
            _waterView.OnTick(changed);
        }

        // Fraction of the way to the next tick, so water moves every frame, not 10 times a second.
        _waterView.Render((float)(_tickAccumulator / tickSeconds));

        _hud.Refresh(_sim, _terrainView.Hovered, _terrainView.LastChunksRebuilt,
            _waterView.ActiveChunks, _terrainView.ChunkTotal);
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
