namespace MineBoss.Sim;

/// <summary>What the view may read of the water.</summary>
public interface IReadOnlyWater
{
    int DepthMm(int x, int z);

    /// <summary>All water added by the source, ever, in mm over one cell.</summary>
    long AddedMm { get; }

    /// <summary>All water that has run off the drain edge, ever.</summary>
    long DrainedMm { get; }

    /// <summary>Water on the map now.</summary>
    long TotalMm { get; }
}
