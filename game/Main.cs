using System.IO;
using System.Text;
using Godot;
using MineBoss.Sim;

namespace MineBoss.Game;

/// <summary>
/// Composition root: loads content, builds the simulation, drives it from the frame clock and shows
/// its state. There are no game systems yet; this proves the Godot project runs the headless sim
/// library on real content (ARC-02, ARC-06).
/// </summary>
public partial class Main : Node
{
    // The seed the game starts from until map setup exists. 1849: the year the player arrives.
    private const ulong DefaultSeed = 1849;

    private Simulation? _sim;
    private MineWorld? _world;
    private TickClock _clock = null!;
    private RichTextLabel _hud = null!;
    private string _materialLines = "";
    private readonly StringBuilder _text = new();

    public override void _Ready()
    {
        _clock = new TickClock();
        _hud = new RichTextLabel
        {
            // Offsets rather than Position/Size: setting Size first was resetting the position to 0.
            OffsetLeft = 16,
            OffsetTop = 16,
            OffsetRight = 1116,
            OffsetBottom = 656,
            BbcodeEnabled = true,
            ScrollActive = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _hud.AddThemeFontSizeOverride("normal_font_size", 18);
        _hud.AddThemeFontOverride("normal_font", new SystemFont { FontNames = new[] { "Consolas", "monospace" } });
        AddChild(_hud);

        try
        {
            GameContent content = ContentLoader.LoadDirectory(DataDirectory());
            _materialLines = DescribeMaterials(content);
            _world = MineWorld.Create(DefaultSeed, content);
            _sim = _world.Sim;
            GD.Print($"World created: terrain {_world.GenerationTime.TotalMilliseconds:F0} ms, " +
                $"water warm-up {_world.WarmUpTime.TotalMilliseconds:F0} ms ({content.Water.WarmupSteps} steps)");
        }
        catch (ContentLoadException ex)
        {
            // Fail fast: never run on half-valid content. Show every error so they can all be fixed at once.
            GD.PushError(ex.Message);
            _hud.Text = "[color=#ff6b6b]" + Escape(ex.Message) + "[/color]";
        }
    }

    public override void _Process(double delta)
    {
        if (_sim is null)
        {
            return;
        }

        int ticks = _clock.Advance(delta);
        for (int i = 0; i < ticks; i++)
        {
            _sim.Step();
        }

        RefreshHud(_sim);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Game speed belongs to the clock, not the sim: it changes when ticks happen, never what they do.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Space:
                _clock.Speed = _clock.Speed == 0 ? 1 : 0;
                break;
            case Key.Key1:
                _clock.Speed = 1;
                break;
            case Key.Key2:
                _clock.Speed = 2;
                break;
            case Key.Key3:
                _clock.Speed = 3;
                break;
            case Key.Key4:
                _clock.Speed = 4;
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>
    /// The repo's data/ folder, next to game/. Exported builds will need data/ shipped beside the
    /// executable; that belongs to the build pipeline (DEV-05).
    /// </summary>
    private static string DataDirectory() =>
        Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "data"));

    private static string DescribeMaterials(GameContent content)
    {
        var text = new StringBuilder();
        text.Append($"Materials  (materials.json v{content.Versions.Materials}, fingerprint {content.Fingerprint:X16})\n");
        foreach (LayerDef layer in content.Layers)
        {
            MaterialDef m = layer.Material;
            string thickness = layer.IsBottom ? "bottom" : $"{layer.MinThicknessCm}-{layer.MaxThicknessCm} cm";
            text.Append($"  [color={m.Colour}]■[/color] {Escape(m.DisplayName),-12} hardness {m.Hardness,2}   {m.DensityKgPerM3} kg/m³   {thickness}\n");
        }

        return text.ToString();
    }

    private void RefreshHud(Simulation sim)
    {
        _text.Clear();
        Line("Mine Boss: simulation core");
        Line($"Seed       {sim.World.Seed}");
        Line($"Tick       {sim.Tick}  ({sim.Tick / (double)Simulation.TicksPerSecond:F1} game-s)");
        Line($"Speed      {(_clock.Speed == 0 ? "paused" : _clock.Speed + "x")}");
        Line($"Systems    {sim.World.Systems.Count}   Entities {sim.World.Entities.Count}");
        Line($"Commands   {sim.CommandLog.Count} applied, {sim.PendingCommandCount} pending");
        Line($"Dropped    {_clock.DroppedTicks} ticks");
        Line($"Hash       {sim.StateHash():X16}");
        if (_world is not null)
        {
            IReadOnlyWater water = _world.Water;
            Line($"Terrain    {_world.Terrain.Width}x{_world.Terrain.Depth} cells, generated in {_world.GenerationTime.TotalMilliseconds:F0} ms");
            // Depths are mm over one cell: 1 mm on a 1 m² cell is 1 L, so scale by the cell's area in m².
            double cellAreaM2 = _world.Terrain.CellSizeCm * _world.Terrain.CellSizeCm / 10_000.0;
            Line($"Water      {water.TotalMm * cellAreaM2 / 1000:F1} m³ on map, {water.DrainedMm * cellAreaM2 / 1000:F1} m³ drained " +
                $"(warm-up {_world.WarmUpTime.TotalMilliseconds:F0} ms)");
        }
        Line("");
        _text.Append(_materialLines);
        Line("");
        Line("Space pause   1-4 speed");
        _hud.Text = _text.ToString();
    }

    // Content text goes into BBCode; a stray '[' in a display name must not become markup.
    private static string Escape(string text) => text.Replace("[", "[lb]");

    // AppendLine writes \r\n on Windows, which Godot renders as a blank line.
    private void Line(string text) => _text.Append(text).Append('\n');
}
