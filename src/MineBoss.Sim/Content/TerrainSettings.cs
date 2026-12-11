namespace MineBoss.Sim;

/// <summary>Map size and the creek-valley generator's shape, from data/terrain.json.</summary>
/// <param name="CellSizeCm">Edge length of one terrain cell. Map scale is still an open decision; this keeps it tunable.</param>
/// <param name="ValleyHalfWidthCells">How far either side of the creek the valley floor reaches before the hills.</param>
/// <param name="ChannelHalfWidthCells">The creek channel is 2 x this + 1 cells wide.</param>
/// <param name="CreekDropCm">How far the creek bed falls from the upstream edge (x = 0) to the drain edge.</param>
/// <param name="BedBaseCm">Creek bed height at the drain edge.</param>
/// <param name="HillBaseCm">Lowest hill height at the drain edge; must be above the bed so banks stay above the creek.</param>
/// <param name="HillReliefCm">Height range of broad hill noise.</param>
/// <param name="HillDetailCm">Height range of fine surface noise.</param>
/// <param name="ScouredInChannel">Layers the creek has washed out of its channel, so the bed exposes what lies beneath.</param>
/// <param name="DebugDigEffortPerTick">Effort per tick of the debug auto-digger (see DigSystem).</param>
public sealed record TerrainSettings(
    int WidthCells,
    int DepthCells,
    int CellSizeCm,
    int ValleyHalfWidthCells,
    int ChannelHalfWidthCells,
    int CreekDropCm,
    int BedBaseCm,
    int HillBaseCm,
    int HillReliefCm,
    int HillDetailCm,
    IReadOnlyList<MaterialDef> ScouredInChannel,
    int DebugDigEffortPerTick);
