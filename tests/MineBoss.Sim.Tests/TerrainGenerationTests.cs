using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

public class TerrainGenerationTests
{
    [Fact]
    public void SameSeedGivesIdenticalTerrain()
    {
        Assert.Equal(MineWorlds.Dry(1849).TerrainHash(), MineWorlds.Dry(1849).TerrainHash());
    }

    [Fact]
    public void DifferentSeedsGiveDifferentTerrain()
    {
        MineWorld a = MineWorlds.Dry(1849);
        MineWorld b = MineWorlds.Dry(1850);
        Assert.NotEqual(a.TerrainHash(), b.TerrainHash());

        // Different in substance, not just somewhere: the creek takes a different line.
        Assert.Contains(Enumerable.Range(0, a.Terrain.Width), x => a.Terrain.CreekCenterZ(x) != b.Terrain.CreekCenterZ(x));
    }

    [Fact]
    public void GenerationDrawsFromTheTerrainStream()
    {
        MineWorld world = MineWorlds.Dry();
        RandomState used = world.Sim.World.Random.Get(TerrainGenerator.StreamName).State;
        RandomState fresh = new RandomStreams(MineWorlds.Seed).Get(TerrainGenerator.StreamName).State;
        Assert.NotEqual(fresh, used);
    }

    [Fact]
    public void MapSizeComesFromContent()
    {
        GameContent small = ContentLoader.Load(TestContent.TerrainWith(r =>
        {
            r["map"]!["widthCells"] = 48;
            r["map"]!["depthCells"] = 40;
        }));
        MineWorld world = MineWorld.Create(1, small);
        Assert.Equal((48, 40), (world.Terrain.Width, world.Terrain.Depth));
    }

    [Fact]
    public void LayerThicknessesStayWithinContentRanges()
    {
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        GameContent content = TestContent.Real;
        int channel = content.Terrain.ChannelHalfWidthCells;

        for (int z = 0; z < terrain.Depth; z++)
        {
            for (int x = 0; x < terrain.Width; x++)
            {
                bool inChannel = Math.Abs(z - terrain.CreekCenterZ(x)) <= channel;
                int total = 0;
                for (int layer = 0; layer < content.Layers.Count - 1; layer++)
                {
                    LayerDef def = content.Layers[layer];
                    int thickness = terrain.ThicknessCm(x, z, layer);
                    total += thickness;
                    if (inChannel && content.Terrain.ScouredInChannel.Contains(def.Material))
                    {
                        Assert.Equal(0, thickness);
                    }
                    else
                    {
                        Assert.InRange(thickness, def.MinThicknessCm!.Value, def.MaxThicknessCm!.Value);
                    }
                }

                Assert.Equal(terrain.SurfaceHeightCm(x, z), terrain.BedrockTopCm(x, z) + total);
            }
        }
    }

    [Fact]
    public void ChannelExposesTheFirstUnscouredLayer()
    {
        MineWorld world = MineWorlds.Dry();
        int gravel = IndexOf("gravel");
        for (int x = 0; x < world.Terrain.Width; x++)
        {
            Assert.Equal(gravel, world.Terrain.ExposedLayer(x, world.Terrain.CreekCenterZ(x)));
        }
    }

    [Fact]
    public void BanksExposeTheTopLayer()
    {
        MineWorld world = MineWorlds.Dry();
        int far = TestContent.Real.Terrain.ChannelHalfWidthCells + 1;
        for (int x = 0; x < world.Terrain.Width; x += 8)
        {
            int z = world.Terrain.CreekCenterZ(x) + far;
            Assert.Equal(0, world.Terrain.ExposedLayer(x, z));
        }
    }

    [Fact]
    public void CreekBedFallsTowardTheDrainEdge()
    {
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        TerrainSettings settings = TestContent.Real.Terrain;
        int previous = int.MaxValue;
        for (int x = 0; x < terrain.Width; x++)
        {
            int bed = terrain.SurfaceHeightCm(x, terrain.CreekCenterZ(x));
            Assert.True(bed <= previous, $"Bed rises at x={x}: {previous} -> {bed}");
            previous = bed;
        }

        int first = terrain.SurfaceHeightCm(0, terrain.CreekCenterZ(0));
        int last = terrain.SurfaceHeightCm(terrain.Width - 1, terrain.CreekCenterZ(terrain.Width - 1));
        Assert.Equal(settings.CreekDropCm, first - last);
        Assert.Equal(settings.BedBaseCm, last);
    }

    [Fact]
    public void BanksStayAboveTheCreekBed()
    {
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        int channel = TestContent.Real.Terrain.ChannelHalfWidthCells;
        for (int x = 0; x < terrain.Width; x++)
        {
            int cz = terrain.CreekCenterZ(x);
            int bed = terrain.SurfaceHeightCm(x, cz);
            for (int z = 0; z < terrain.Depth; z++)
            {
                if (Math.Abs(z - cz) > channel)
                {
                    Assert.True(terrain.SurfaceHeightCm(x, z) > bed, $"Bank at ({x}, {z}) is not above the bed");
                }
            }
        }
    }

    [Fact]
    public void CreekSourceIsTheChannelOnTheUpstreamEdge()
    {
        MineWorld world = MineWorlds.Dry();
        int cz = world.Terrain.CreekCenterZ(0);
        int half = TestContent.Real.Terrain.ChannelHalfWidthCells;
        int[] expected = Enumerable.Range(cz - half, 2 * half + 1).Select(z => z * world.Terrain.Width).ToArray();
        Assert.Equal(expected, world.WaterSystem().SourceCells);
    }

    [Fact]
    public void NewWorldReportsNoChangedCells()
    {
        Assert.Empty(MineWorlds.Dry().Terrain.ChangedCells);
    }

    private static int IndexOf(string materialId) =>
        TestContent.Real.Layers.Select((l, i) => (l, i)).First(p => p.l.Material.Id == materialId).i;
}
