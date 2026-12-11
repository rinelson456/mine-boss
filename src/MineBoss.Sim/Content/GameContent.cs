namespace MineBoss.Sim;

/// <summary>
/// All loaded content definitions (ARC-06). Read-only once loaded: nothing at runtime changes content,
/// so the sim can treat it as constant input alongside the seed.
/// </summary>
public sealed class GameContent
{
    private readonly Dictionary<string, MaterialDef> _materialsById;

    internal GameContent(
        ContentVersions versions,
        IReadOnlyList<MaterialDef> materials,
        IReadOnlyList<LayerDef> layers,
        TerrainSettings terrain,
        WaterSettings water)
    {
        Versions = versions;
        Terrain = terrain;
        Water = water;
        // Read-only wrappers over private copies: callers can't cast back to a list and edit content.
        Materials = Array.AsReadOnly(materials.ToArray());
        Layers = Array.AsReadOnly(layers.ToArray());
        _materialsById = materials.ToDictionary(m => m.Id, StringComparer.Ordinal);
        Fingerprint = ComputeFingerprint();
    }

    /// <summary>Format version of each content file.</summary>
    public ContentVersions Versions { get; }

    /// <summary>Map size and creek-valley generator settings (terrain.json).</summary>
    public TerrainSettings Terrain { get; }

    /// <summary>Water tuning (water.json).</summary>
    public WaterSettings Water { get; }

    /// <summary>Materials in file order.</summary>
    public IReadOnlyList<MaterialDef> Materials { get; }

    /// <summary>Default layer stack, top to bottom; the last entry is the bottom layer.</summary>
    public IReadOnlyList<LayerDef> Layers { get; }

    /// <summary>
    /// Hash of every sim-relevant content value. Part of the state hash so runs on different
    /// content can't produce matching hashes, even if someone forgets to bump a version.
    /// Display names and colours are left out: a colour tweak must not invalidate replays.
    /// </summary>
    public ulong Fingerprint { get; }

    public MaterialDef Material(string id) =>
        _materialsById.TryGetValue(id, out MaterialDef? material)
            ? material
            : throw new KeyNotFoundException($"No material with id '{id}'.");

    public bool TryGetMaterial(string id, out MaterialDef? material) => _materialsById.TryGetValue(id, out material);

    internal void AppendHash(StateHasher hasher)
    {
        Versions.AppendHash(hasher);
        hasher.Add(Fingerprint);
    }

    private ulong ComputeFingerprint()
    {
        var hasher = new StateHasher();
        Versions.AppendHash(hasher);
        hasher.Add(Materials.Count);
        foreach (MaterialDef material in Materials)
        {
            hasher.Add(material.Id);
            hasher.Add(material.Hardness);
            hasher.Add(material.DensityKgPerM3);
        }

        hasher.Add(Layers.Count);
        foreach (LayerDef layer in Layers)
        {
            hasher.Add(layer.Material.Id);
            hasher.Add(layer.MinThicknessCm ?? -1);
            hasher.Add(layer.MaxThicknessCm ?? -1);
        }

        // Every terrain and water setting changes the simulation, so all of them are fingerprinted.
        TerrainSettings t = Terrain;
        hasher.AddAll(stackalloc int[]
        {
            t.WidthCells, t.DepthCells, t.CellSizeCm, t.ValleyHalfWidthCells, t.ChannelHalfWidthCells,
            t.CreekDropCm, t.BedBaseCm, t.HillBaseCm, t.HillReliefCm, t.HillDetailCm, t.DebugDigEffortPerTick,
        });
        hasher.Add(t.ScouredInChannel.Count);
        foreach (MaterialDef material in t.ScouredInChannel)
        {
            hasher.Add(material.Id);
        }

        WaterSettings w = Water;
        hasher.AddAll(stackalloc int[] { w.SourceInflowMmPerStep, w.DampingPermille, w.GainPermille, w.WarmupSteps });

        return hasher.Value;
    }
}

/// <summary>Format version of each content file, in the state hash alongside the fingerprint.</summary>
public readonly record struct ContentVersions(int Materials, int Terrain, int Water)
{
    internal void AppendHash(StateHasher hasher)
    {
        hasher.Add(Materials);
        hasher.Add(Terrain);
        hasher.Add(Water);
    }
}
