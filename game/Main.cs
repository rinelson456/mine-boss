using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Godot;
using MineBoss.Game.View;
using MineBoss.Sim;

namespace MineBoss.Game;

/// <summary>
/// Composition root: loads content, builds the world and the views, and drives the fixed tick from frame
/// time. The views read the sim through read-only interfaces and the per-tick changed-cells set; the
/// only way anything here changes the sim is <see cref="Simulation.Enqueue"/>.
/// </summary>
public partial class Main : Node3D
{
    // The seed the game starts from until map setup exists. 1849: the year the player arrives.
    private const ulong DefaultSeed = 1849;

    // The debug dig tool: what one click orders. Effort per tick comes from terrain.json.
    private const int DebugDigRadiusCells = 1;
    private const int DebugDigDepthCm = 50;

    private const string BenchmarkFlag = "--dig-benchmark";
    private const string SaveLoadCheckFlag = "--save-load-check";
    // Start with the debug overlay shown, optionally with its heatmap. For --dig-benchmark the heavier case is
    // the overlay without the heatmap: the heatmap hides the water, so water meshes aren't rebuilt.
    private const string OverlayFlag = "--debug-overlay";
    private const string HeatmapFlag = "--heatmap";

    // The overlay's state hash is recomputed at most this often, so it never becomes a per-frame cost.
    private const double HashIntervalSeconds = 0.25;
    private const string QuickSaveFile = "quicksave.mbsave";

    private GameContent _content = null!;
    private LayerPalette _palette = null!;
    private OrbitCamera _camera = null!;
    private MineWorld _world = null!;
    private TickClock _clock = null!;
    private TerrainView _terrainView = null!;
    private WaterView _waterView = null!;
    private GameHud _hud = null!;
    private DebugOverlay _overlay = null!;
    private ulong _overlayHash;
    private long _overlayHashTick = -1;
    private double _sinceHash = double.MaxValue;
    private bool _ready;

    public override void _Ready()
    {
        GameContent content;
        try
        {
            content = ContentLoader.LoadDirectory(DataDirectory());
        }
        catch (ContentLoadException ex)
        {
            // Fail fast: never run on half-valid content. Show every error so they can all be fixed at once.
            GD.PushError(ex.Message);
            ShowContentErrors(ex.Message);
            return;
        }

        _content = content;
        _world = MineWorld.Create(DefaultSeed, content);
        GD.Print($"World created: terrain {_world.GenerationTime.TotalMilliseconds:F0} ms, " +
            $"water warm-up {_world.WarmUpTime.TotalMilliseconds:F0} ms ({content.Water.WarmupSteps} steps)");
        _clock = new TickClock();
        IReadOnlyTerrain terrain = _world.Terrain;
        _palette = new LayerPalette(content);

        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            },
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50f, -35f, 0f), ShadowEnabled = true });

        float cellM = terrain.CellSizeCm / 100f;
        float extentX = (terrain.Width - 1) * cellM;
        float extentZ = (terrain.Depth - 1) * cellM;
        _camera = new OrbitCamera();
        AddChild(_camera);
        _camera.Setup(new Vector3(extentX / 2, 10f, extentZ / 2), new Vector3(0, 10f, 0), new Vector3(extentX, 10f, extentZ));
        _camera.MakeCurrent();

        _overlay = new DebugOverlay();
        AddChild(_overlay);
        _overlay.Setup(_palette);

        BuildWorldViews();

        _hud = new GameHud();
        AddChild(_hud);
        _hud.Setup(terrain, _world.Water, _palette, DebugDigRadiusCells, DebugDigDepthCm);
        // Speed belongs to the clock, not the sim: it changes when ticks happen, never what they do.
        _hud.SpeedRequested += speed => _clock.Speed = speed;

        _ready = true;
        string[] args = OS.GetCmdlineArgs().Concat(OS.GetCmdlineUserArgs()).ToArray();
        if (args.Contains(OverlayFlag))
        {
            _overlay.SetShown(true);
            _overlay.SetHeatmap(args.Contains(HeatmapFlag));
        }

        if (args.Contains(BenchmarkFlag))
        {
            StartBenchmark();
        }
        else if (args.Contains(SaveLoadCheckFlag))
        {
            _saveLoadCheck = true;
            _clock.Speed = 0; // the check steps the sim itself
        }
    }

    public override void _Process(double delta)
    {
        if (!_ready)
        {
            return;
        }

        // Main processes before its children, so this closes out the previous frame, including its
        // picking and rendering.
        long now = Stopwatch.GetTimestamp();
        if (_lastFrameStart != 0)
        {
            FrameProfiler.EndFrame((now - _lastFrameStart) * 1000.0 / Stopwatch.Frequency);
        }

        _lastFrameStart = now;
        if (_benchmark)
        {
            AdvanceBenchmark(delta);
        }

        if (_saveLoadCheck)
        {
            AdvanceSaveLoadCheck();
        }

        Simulation sim = _world.Sim;
        int ticks = _clock.Advance(delta);
        for (int i = 0; i < ticks; i++)
        {
            using (FrameProfiler.Measure(ProfileSection.SimTick))
            {
                sim.Step();
            }

            // Read after every tick: the next tick starts a new changed-cells set.
            IReadOnlyList<int> changed = _world.Terrain.ChangedCells;
            using (FrameProfiler.Measure(ProfileSection.TerrainMesh))
            {
                _terrainView.OnTick(changed);
            }

            using (FrameProfiler.Measure(ProfileSection.WaterTick))
            {
                _waterView.OnTick(changed);
            }
        }

        using (FrameProfiler.Measure(ProfileSection.TerrainMesh))
        {
            _terrainView.RebuildDirty();
        }

        // Fraction of the way to the next tick, so water moves every frame rather than 10 times a second.
        // Hidden while the overlay's heatmap is on; it still takes each tick's snapshot in OnTick.
        if (_waterView.Visible)
        {
            using (FrameProfiler.Measure(ProfileSection.WaterMesh))
            {
                _waterView.Render((float)_clock.Alpha);
            }
        }

        using (FrameProfiler.Measure(ProfileSection.Overlay))
        {
            if (_overlay.Shown)
            {
                _sinceHash += delta;
                // Hash on a frame with no tick where possible, for the same reason the overlay defers its redraws.
                bool due = _sinceHash >= HashIntervalSeconds && (ticks == 0 || _sinceHash >= 4 * HashIntervalSeconds);
                if (sim.Tick != _overlayHashTick && due)
                {
                    _overlayHash = sim.StateHash();
                    _overlayHashTick = sim.Tick;
                    _sinceHash = 0;
                }

                _overlay.Refresh(new OverlayState(sim.Tick, _overlayHash, _overlayHashTick, ticks == 0));
            }
        }

        using (FrameProfiler.Measure(ProfileSection.Hud))
        {
            _hud.Refresh(new HudState(
                sim.Tick,
                _clock.Speed,
                sim.World.Entities.Store<DigOrder>().Count,
                _terrainView.Hovered,
                _terrainView.LastChunksRebuilt,
                _waterView.ActiveChunks,
                _terrainView.ChunkTotal,
                _terrainView.StrataColoring));
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_ready || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.F6:
                QuickSave();
                break;
            case Key.F9:
                QuickLoad();
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>Terrain and water views for the current world. Rebuilt from scratch after a load.</summary>
    private void BuildWorldViews()
    {
        _terrainView = new TerrainView();
        AddChild(_terrainView);
        _terrainView.Setup(_world.Terrain, _palette, _camera);
        _terrainView.DigRequested += cell => _world.Sim.Enqueue(
            new DigCommand(cell.X, cell.Y, DebugDigRadiusCells, DebugDigDepthCm, _world.DebugDigger));

        _waterView = new WaterView();
        AddChild(_waterView);
        _waterView.Setup(_world.Terrain, _world.Water);

        _overlay.Bind(_world.Terrain, _world.Water, _world.DigOrders, _terrainView, _waterView);
        _overlayHashTick = -1;
    }

    // Input runs between frames, never inside a tick, so the sim is always between ticks here (ARC-07).
    private void QuickSave()
    {
        string path = Path.Combine(SaveDirectory(), QuickSaveFile);
        string temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(SaveDirectory());
            var clock = Stopwatch.StartNew();
            using (var file = File.Create(temp))
            {
                _world.Save(file);
            }

            // Write then rename, so a crash mid-save can't leave a half-written quick save.
            File.Move(temp, path, overwrite: true);
            GD.Print($"Quick save: tick {_world.Sim.Tick}, {new FileInfo(path).Length / 1024} KB, {clock.ElapsedMilliseconds} ms -> {path}");
            _hud.ShowMessage($"Quick saved (tick {_world.Sim.Tick})");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"Quick save failed: {e.Message}");
            _hud.ShowMessage($"Quick save failed: {e.Message}", error: true);
        }
    }

    private void QuickLoad()
    {
        string path = Path.Combine(SaveDirectory(), QuickSaveFile);
        if (!File.Exists(path))
        {
            _hud.ShowMessage("No quick save yet: press F6 to make one.", error: true);
            return;
        }

        MineWorld loaded;
        try
        {
            // Read it all first: the running world is only replaced once the whole save has loaded.
            using var stream = new MemoryStream(File.ReadAllBytes(path));
            loaded = MineWorld.Load(stream, _content);
        }
        catch (SaveLoadException e)
        {
            GD.PushError($"Quick load failed: {e.Message}");
            _hud.ShowMessage($"Quick load failed: {e.Message}", error: true);
            return;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"Quick load failed: {e.Message}");
            _hud.ShowMessage($"Quick load failed: {e.Message}", error: true);
            return;
        }

        _terrainView.QueueFree();
        _waterView.QueueFree();
        _world = loaded;
        BuildWorldViews();
        _hud.Bind(_world.Terrain, _world.Water);
        GD.Print($"Quick load: tick {_world.Sim.Tick} in {_world.LoadTime.TotalMilliseconds:F0} ms, state {_world.Sim.StateHash():X16}");
        _hud.ShowMessage($"Quick loaded (tick {_world.Sim.Tick})");
    }

    /// <summary>
    /// game/saves/ when running from the editor or the repo (gitignored); user://saves in exported builds,
    /// where res:// is read-only.
    /// </summary>
    private static string SaveDirectory() =>
        OS.HasFeature("editor")
            ? Path.Combine(ProjectSettings.GlobalizePath("res://"), "saves")
            : ProjectSettings.GlobalizePath("user://saves");

    /// <summary>
    /// The repo's data/ folder, next to game/. Exported builds will need data/ shipped beside the executable;
    /// that belongs to the build pipeline (DEV-05).
    /// </summary>
    private static string DataDirectory() =>
        Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "data"));

    private void ShowContentErrors(string message)
    {
        var layer = new CanvasLayer();
        var label = new RichTextLabel
        {
            OffsetLeft = 16,
            OffsetTop = 16,
            OffsetRight = 1136,
            OffsetBottom = 640,
            BbcodeEnabled = true,
            ScrollActive = false,
        };
        label.AddThemeFontOverride("normal_font", new SystemFont { FontNames = new[] { "Consolas", "monospace" } });
        label.AddThemeFontSizeOverride("normal_font_size", 18);
        label.Text = "[color=#ff6b6b]" + message.Replace("[", "[lb]") + "[/color]";
        layer.AddChild(label);
        AddChild(layer);
    }

    // --dig-benchmark: 4x speed; 3 s warm-up, 3 s idle measurement, 8 s holding debug dig on a chunk-border
    // cell beside the creek, then print both windows and quit.
    private const double WarmUpEnd = 3;
    private const double IdleEnd = 6;
    private const double DigEnd = 14;
    private bool _benchmark;
    private double _benchmarkTime;
    private long _lastFrameStart;
    private string _idleReport = "";

    // --save-load-check: the milestone 2 exit test through the game's own F6/F9 path (file, world swap,
    // view rebuild). Frame 10: dig, quick save, run 100 ticks. Frame 20: quick load, run the same 100
    // ticks, compare every hash. Frame 40: quit (the frames between let the rebuilt views render).
    private const int CheckTicks = 100;
    private bool _saveLoadCheck;
    private int _checkFrame;
    private ulong[] _checkHashes = Array.Empty<ulong>();

    private void AdvanceSaveLoadCheck()
    {
        _checkFrame++;
        if (_checkFrame == 10)
        {
            _world.Sim.Enqueue(new DigCommand(30, _world.Terrain.CreekCenterZ(30) + 3, 2, 120, _world.DebugDigger));
            StepForCheck(5);
            _world.Sim.Enqueue(new DigCommand(60, 20, 1, 80, _world.DebugDigger)); // pending at save time
            QuickSave();
            _checkHashes = StepForCheck(CheckTicks);
        }
        else if (_checkFrame == 20)
        {
            QuickLoad();
            ulong[] again = StepForCheck(CheckTicks);
            int diverged = Enumerable.Range(0, CheckTicks).FirstOrDefault(i => again[i] != _checkHashes[i], -1);
            GD.Print(diverged < 0
                ? $"SAVE-LOAD CHECK PASSED: {CheckTicks} ticks after quick load match the run after quick save, every tick."
                : $"SAVE-LOAD CHECK FAILED: first difference at tick offset {diverged}.");
        }
        else if (_checkFrame == 40)
        {
            GetTree().Quit();
        }
    }

    private ulong[] StepForCheck(int ticks)
    {
        var hashes = new ulong[ticks];
        for (int i = 0; i < ticks; i++)
        {
            _world.Sim.Step();
            _terrainView.OnTick(_world.Terrain.ChangedCells);
            _waterView.OnTick(_world.Terrain.ChangedCells);
            hashes[i] = _world.Sim.StateHash();
        }

        return hashes;
    }

    private void StartBenchmark()
    {
        _benchmark = true;
        // Vsync would pin every frame to the monitor's refresh and hide the real cost.
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        _clock.Speed = 4;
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
            _idleReport = FrameProfiler.Report("idle, 4x");
            FrameProfiler.ResetWindow();
            const int x = ChunkMath.ChunkSize; // on a chunk border, so each dig touches two chunks
            int z = _world.Terrain.CreekCenterZ(x) + 3;
            Vector3 cell = _terrainView.CellToWorld(x, z);
            _terrainView.BeginScriptedHold(GetViewport().GetCamera3D().UnprojectPosition(cell));
        }

        if (Crossed(DigEnd))
        {
            _terrainView.EndScriptedHold();
            GD.Print(_idleReport);
            GD.Print(FrameProfiler.Report("holding debug dig, 4x"));
            GD.Print($"Terrain removed: {Enumerable.Range(0, _world.Terrain.LayerCount).Sum(l => _world.Terrain.RemovedVolumeCm3(l)) / 1_000_000.0:0.00} m³, " +
                $"open dig orders {_world.Sim.World.Entities.Store<DigOrder>().Count}");
            GetTree().Quit();
        }
    }
}
