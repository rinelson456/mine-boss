using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>
/// Test-only stand-in for real systems: prospectors wandering a grid. Walkers with a target head
/// for it most ticks; the rest of the time they step randomly. Enough random draws and command
/// effects to make a determinism test meaningful without shipping fake content in the library.
/// </summary>
public sealed class WalkerSystem : ISimSystem
{
    public const string StreamName = "walkers";

    private readonly SimRandom _random;
    private readonly int[] _x;
    private readonly int[] _z;
    private readonly int[] _targetX;
    private readonly int[] _targetZ;

    public WalkerSystem(RandomStreams streams, int walkerCount, int mapSize)
    {
        _random = streams.Get(StreamName);
        MapSize = mapSize;
        _x = new int[walkerCount];
        _z = new int[walkerCount];
        _targetX = new int[walkerCount];
        _targetZ = new int[walkerCount];
        for (int i = 0; i < walkerCount; i++)
        {
            _x[i] = _random.NextInt(mapSize);
            _z[i] = _random.NextInt(mapSize);
            _targetX[i] = -1;
            _targetZ[i] = -1;
        }
    }

    public string Name => "Walkers";

    public int MapSize { get; }

    public int Count => _x.Length;

    public (int X, int Z) Position(int walker) => (_x[walker], _z[walker]);

    public bool SetTarget(int walker, int x, int z)
    {
        if (walker < 0 || walker >= Count || x < 0 || z < 0 || x >= MapSize || z >= MapSize)
        {
            return false;
        }

        _targetX[walker] = x;
        _targetZ[walker] = z;
        return true;
    }

    public void Step(SimWorld world)
    {
        for (int i = 0; i < Count; i++)
        {
            int dx;
            int dz;
            if (_targetX[i] >= 0 && _random.Chance(3, 4))
            {
                dx = Math.Sign(_targetX[i] - _x[i]);
                dz = Math.Sign(_targetZ[i] - _z[i]);
            }
            else
            {
                dx = _random.NextInt(-1, 2);
                dz = _random.NextInt(-1, 2);
            }

            _x[i] = Math.Clamp(_x[i] + dx, 0, MapSize - 1);
            _z[i] = Math.Clamp(_z[i] + dz, 0, MapSize - 1);
        }
    }

    public void AppendHash(StateHasher hasher)
    {
        hasher.Add(Count);
        for (int i = 0; i < Count; i++)
        {
            hasher.Add(_x[i]);
            hasher.Add(_z[i]);
            hasher.Add(_targetX[i]);
            hasher.Add(_targetZ[i]);
        }
    }
}
