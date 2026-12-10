using System;

namespace GodotTerrain.Sim;

// Builds a creek valley: rolling benches either side, a meandering creek whose bed exposes
// gravel, and a pay streak that thickens toward the creek line, as placer gold does.
// Integer-only noise so the same seed always gives the same ground (ARC-03).
public static class TerrainGenerator
{
    public static TerrainGrid Generate(int width, int depth, ulong seed)
    {
        var grid = new TerrainGrid(width, depth);
        Span<int> loose = stackalloc int[TerrainGrid.LooseLayerCount];

        const int valleyHalfWidth = 22;
        for (int z = 0; z < depth; z++)
        for (int x = 0; x < width; x++)
        {
            // Creek meanders across the middle 40% of the map.
            int creekZ = depth * 3 / 10 + Noise(seed ^ 0xC4EE_C4EE, x, 0, 32) * (depth * 4 / 10) / 1000;
            int distance = Math.Abs(z - creekZ);
            int closeness = Math.Max(0, valleyHalfWidth - distance) * 1000 / valleyHalfWidth; // 0..1000
            int valleyCm = (int)(450L * closeness * closeness / 1_000_000);
            bool inChannel = distance <= 2;

            int surfaceCm = 1200
                + Noise(seed, x, z, 48) * 700 / 1000
                + Noise(seed + 1, x, z, 12) * 120 / 1000
                - valleyCm;

            // The creek has scoured its bed down to gravel.
            loose[(int)Layer.Topsoil] = inChannel ? 0 : 20 + Noise(seed + 2, x, z, 16) * 30 / 1000;
            loose[(int)Layer.Overburden] = inChannel
                ? 0
                : (60 + Noise(seed + 3, x, z, 24) * 180 / 1000) * (1000 - closeness / 2) / 1000;
            loose[(int)Layer.Gravel] = 60 + Noise(seed + 4, x, z, 20) * 100 / 1000;
            loose[(int)Layer.PayStreak] = 10 + Noise(seed + 5, x, z, 10) * 30 / 1000 + closeness * 60 / 1000;

            int looseTotal = 0;
            foreach (int t in loose) looseTotal += t;
            grid.SetColumn(x, z, surfaceCm - looseTotal, loose);
        }

        return grid;
    }

    // Smoothed value noise in 0..1000. Coordinates are non-negative, so plain division is floor.
    private static int Noise(ulong seed, int x, int z, int scale)
    {
        int ix = x / scale, iz = z / scale;
        int sx = SmoothStep((x - ix * scale) * 1000 / scale);
        int sz = SmoothStep((z - iz * scale) * 1000 / scale);

        int a = Lattice(seed, ix, iz), b = Lattice(seed, ix + 1, iz);
        int c = Lattice(seed, ix, iz + 1), d = Lattice(seed, ix + 1, iz + 1);
        int near = a + (b - a) * sx / 1000;
        int far = c + (d - c) * sx / 1000;
        return near + (far - near) * sz / 1000;
    }

    private static int SmoothStep(int t) => (int)((long)t * t * (3000 - 2 * t) / 1_000_000);

    private static int Lattice(ulong seed, int x, int z)
    {
        // SplitMix64 finaliser over the coordinates: cheap, well mixed, platform-independent.
        ulong h = seed ^ ((ulong)(uint)x * 0x9E3779B97F4A7C15UL) ^ ((ulong)(uint)z * 0xC2B2AE3D27D4EB4FUL);
        h ^= h >> 33; h *= 0xFF51AFD7ED558CCDUL;
        h ^= h >> 33; h *= 0xC4CEB9FE1A85EC53UL;
        h ^= h >> 33;
        return (int)(h % 1001);
    }
}
