using System;
using Godot;
using GodotTerrain.Sim;
using GodotTerrain.View;

namespace GodotTerrain;

// Composition root: builds sim and view, then drives the fixed tick from frame time.
public partial class Main : Node3D
{
    private const int MapSize = 128;
    private const ulong Seed = 1849;

    private TerrainSim _sim = null!;
    private TerrainView _view = null!;
    private double _tickAccumulator;

    public override void _Ready()
    {
        _sim = new TerrainSim(TerrainGenerator.Generate(MapSize, MapSize, Seed));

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

        float extent = (MapSize - 1) * TerrainChunk.CellSizeM;
        var camera = new OrbitCamera();
        AddChild(camera);
        camera.Setup(new Vector3(extent / 2, 10f, extent / 2), new Vector3(0, 10f, 0), new Vector3(extent, 10f, extent));
        camera.MakeCurrent();

        _view = new TerrainView();
        AddChild(_view);
        _view.Setup(_sim, camera);
    }

    public override void _Process(double delta)
    {
        // Cap catch-up after a hitch so a long frame cannot trigger a burst of ticks.
        _tickAccumulator += Math.Min(delta, 0.25);
        const double tickSeconds = 1.0 / TerrainSim.TicksPerSecond;
        while (_tickAccumulator >= tickSeconds)
        {
            _tickAccumulator -= tickSeconds;
            _view.OnTerrainChanged(_sim.Step());
        }
    }
}
