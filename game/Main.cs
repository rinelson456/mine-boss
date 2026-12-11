using System.Text;
using Godot;
using MineBoss.Sim;

namespace MineBoss.Game;

/// <summary>
/// Composition root: builds the simulation, drives it from the frame clock and shows its state.
/// There are no game systems yet; this proves the Godot project runs the headless sim library (ARC-02).
/// </summary>
public partial class Main : Node
{
    // The seed the game starts from until map setup exists. 1849: the year the player arrives.
    private const ulong DefaultSeed = 1849;

    private Simulation _sim = null!;
    private TickClock _clock = null!;
    private Label _hud = null!;
    private readonly StringBuilder _text = new();

    public override void _Ready()
    {
        _sim = new Simulation(DefaultSeed);
        _clock = new TickClock();

        _hud = new Label { Position = new Vector2(16, 16) };
        _hud.AddThemeFontSizeOverride("font_size", 18);
        _hud.AddThemeFontOverride("font", new SystemFont { FontNames = new[] { "Consolas", "monospace" } });
        AddChild(_hud);
    }

    public override void _Process(double delta)
    {
        int ticks = _clock.Advance(delta);
        for (int i = 0; i < ticks; i++)
        {
            _sim.Step();
        }

        RefreshHud();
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

    private void RefreshHud()
    {
        _text.Clear();
        Line("Mine Boss: simulation core");
        Line($"Seed       {_sim.World.Seed}");
        Line($"Tick       {_sim.Tick}  ({_sim.Tick / (double)Simulation.TicksPerSecond:F1} game-s)");
        Line($"Speed      {(_clock.Speed == 0 ? "paused" : _clock.Speed + "x")}");
        Line($"Systems    {_sim.World.Systems.Count}");
        Line($"Commands   {_sim.CommandLog.Count} applied, {_sim.PendingCommandCount} pending");
        Line($"Dropped    {_clock.DroppedTicks} ticks");
        Line($"Hash       {_sim.StateHash():X16}");
        Line("");
        Line("Space pause   1-4 speed");
        _hud.Text = _text.ToString();
    }

    // AppendLine writes \r\n on Windows, which Label renders as a blank line.
    private void Line(string text) => _text.Append(text).Append('\n');
}
