namespace MineBoss.Sim;

/// <summary>
/// Builds a creek valley from the world seed: benches either side, a meandering creek whose channel
/// has been scoured down to the layers named in terrain.json, and a grade toward x = max so the creek
/// drains off that edge. Shape values come from content; noise comes from the sim's own random stream.
/// </summary>
public static class TerrainGenerator
{
    public const string StreamName = "terrain-generation";

    // Noise feature sizes in cells. Algorithm details rather than design values, so they stay in code.
    private const int MeanderScale = 32;
    private const int HillScale = 48;
    private const int DetailScale = 12;
    private const int ThicknessScale = 20;

    // The channel floor has a slight V so the thread of the stream runs down the middle.
    private const int ChannelVeeCmPerCell = 3;

    public static void Generate(TerrainSystem terrain, GameContent content, SimRandom random)
    {
        TerrainSettings s = content.Terrain;
        int width = terrain.Width;
        int depth = terrain.Depth;

        // Lattices are drawn in this fixed order; changing it changes every map for a seed.
        var meander = new ValueNoise(random, width, 1, MeanderScale);
        var hills = new ValueNoise(random, width, depth, HillScale);
        var detail = new ValueNoise(random, width, depth, DetailScale);
        int looseLayers = content.Layers.Count - 1;
        var thicknessNoise = new ValueNoise[looseLayers];
        var scoured = new bool[looseLayers];
        for (int layer = 0; layer < looseLayers; layer++)
        {
            thicknessNoise[layer] = new ValueNoise(random, width, depth, ThicknessScale);
            scoured[layer] = s.ScouredInChannel.Contains(content.Layers[layer].Material);
        }

        for (int x = 0; x < width; x++)
        {
            // The creek meanders across the middle 40% of the map.
            terrain.SetCreekCenterZ(x, depth * 3 / 10 + meander.Sample(x, 0) * (depth * 4 / 10) / 1000);
        }

        Span<int> thickness = stackalloc int[looseLayers];
        for (int z = 0; z < depth; z++)
        {
            for (int x = 0; x < width; x++)
            {
                int distance = Math.Abs(z - terrain.CreekCenterZ(x));
                int closeness = Math.Max(0, s.ValleyHalfWidthCells - distance) * 1000 / s.ValleyHalfWidthCells; // 0..1000
                bool inChannel = distance <= s.ChannelHalfWidthCells;

                int gradeCm = width > 1 ? s.CreekDropCm * (width - 1 - x) / (width - 1) : 0;
                int bedCm = s.BedBaseCm + gradeCm;
                int hillsCm = s.HillBaseCm + gradeCm
                    + hills.Sample(x, z) * s.HillReliefCm / 1000
                    + detail.Sample(x, z) * s.HillDetailCm / 1000;

                // The bed is graded with no noise so water always has a downhill path to the drain.
                int surfaceCm = inChannel
                    ? bedCm + distance * ChannelVeeCmPerCell
                    : hillsCm - (int)((long)(hillsCm - bedCm) * closeness * closeness / 1_000_000);

                int looseTotal = 0;
                for (int layer = 0; layer < looseLayers; layer++)
                {
                    LayerDef def = content.Layers[layer];
                    int min = def.MinThicknessCm!.Value;
                    int max = def.MaxThicknessCm!.Value;
                    thickness[layer] = inChannel && scoured[layer]
                        ? 0
                        : min + thicknessNoise[layer].Sample(x, z) * (max - min) / 1000;
                    looseTotal += thickness[layer];
                }

                terrain.SetColumn(x, z, surfaceCm - looseTotal, thickness);
            }
        }
    }

    /// <summary>The creek's source: its channel cells on the upstream edge (x = 0).</summary>
    public static IReadOnlyList<int> SourceCells(TerrainSystem terrain, TerrainSettings settings)
    {
        var cells = new List<int>();
        int centre = terrain.CreekCenterZ(0);
        for (int z = centre - settings.ChannelHalfWidthCells; z <= centre + settings.ChannelHalfWidthCells; z++)
        {
            if (terrain.InBounds(0, z))
            {
                cells.Add(terrain.CellIndex(0, z));
            }
        }

        return cells;
    }
}
