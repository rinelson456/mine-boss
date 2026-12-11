namespace MineBoss.Sim;

/// <summary>
/// Turns real frame time into a whole number of sim ticks (ARC-02). It lives outside the sim state:
/// game speed and pausing decide how fast ticks happen, never what a tick does.
/// Time is kept in integer microseconds so accumulated frames don't drift (0.1 s x 10 is exactly 1 s).
/// </summary>
public sealed class TickClock
{
    private const long MicrosPerSecond = 1_000_000;

    private readonly long _microsPerTick;
    private long _pendingMicros;
    private int _speed = 1;

    /// <param name="ticksPerSecond">Ticks per game-second at 1x; must divide one million.</param>
    /// <param name="maxTicksPerAdvance">
    /// Cap per frame. After a long stall (loading, a breakpoint) the game slows down instead of
    /// running hundreds of catch-up ticks in one frame and stalling again.
    /// </param>
    public TickClock(int ticksPerSecond = Simulation.TicksPerSecond, int maxTicksPerAdvance = 8)
    {
        if (ticksPerSecond <= 0 || MicrosPerSecond % ticksPerSecond != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ticksPerSecond), "Must be positive and divide 1,000,000.");
        }

        if (maxTicksPerAdvance <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTicksPerAdvance), "Must be positive.");
        }

        _microsPerTick = MicrosPerSecond / ticksPerSecond;
        MaxTicksPerAdvance = maxTicksPerAdvance;
    }

    public int MaxTicksPerAdvance { get; }

    /// <summary>Game speed multiplier: 0 is paused, 1 is normal.</summary>
    public int Speed
    {
        get => _speed;
        set
        {
            if (value < 0 || value > MaxSpeed)
            {
                throw new ArgumentOutOfRangeException(nameof(value), $"Speed must be 0..{MaxSpeed}.");
            }

            _speed = value;
        }
    }

    public const int MaxSpeed = 8;

    /// <summary>Ticks skipped by the per-frame cap since creation, for the debug overlay.</summary>
    public long DroppedTicks { get; private set; }

    /// <summary>How far we are towards the next tick (0..1), for interpolating the view between ticks.</summary>
    public double Alpha => (double)_pendingMicros / _microsPerTick;

    /// <summary>Adds a frame's real time and returns how many ticks the host should run now.</summary>
    public int Advance(double realSeconds)
    {
        if (realSeconds < 0 || double.IsNaN(realSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(realSeconds), "Must be a non-negative number.");
        }

        if (_speed == 0)
        {
            return 0;
        }

        _pendingMicros += (long)Math.Round(realSeconds * MicrosPerSecond) * _speed;
        long ticks = _pendingMicros / _microsPerTick;
        _pendingMicros -= ticks * _microsPerTick;

        if (ticks > MaxTicksPerAdvance)
        {
            DroppedTicks += ticks - MaxTicksPerAdvance;
            ticks = MaxTicksPerAdvance;
        }

        return (int)ticks;
    }
}
