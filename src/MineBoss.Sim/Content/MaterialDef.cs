namespace MineBoss.Sim;

/// <summary>A terrain material (TER-01), loaded from data/materials.json.</summary>
/// <param name="Id">Stable id used in data and saves, e.g. "pay_streak".</param>
/// <param name="Hardness">Relative digging effort, 1 (loose topsoil) to 10 (bedrock). TER-02 will turn this into dig rates.</param>
/// <param name="DensityKgPerM3">In-place density, used for haul weights.</param>
/// <param name="DisplayName">View only; not part of the content fingerprint.</param>
/// <param name="Colour">View only; not part of the content fingerprint.</param>
public sealed record MaterialDef(string Id, string DisplayName, ContentColour Colour, int Hardness, int DensityKgPerM3);

/// <summary>
/// One layer of the default stack, top to bottom. Thickness is a range the terrain generator
/// draws from; the bottom layer (bedrock) extends down without limit, so it has none.
/// </summary>
public sealed record LayerDef(MaterialDef Material, int? MinThicknessCm, int? MaxThicknessCm)
{
    public bool IsBottom => MinThicknessCm is null;
}
