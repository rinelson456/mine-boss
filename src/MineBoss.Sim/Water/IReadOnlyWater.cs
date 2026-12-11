namespace MineBoss.Sim;

/// <summary>What the view may read of the water.</summary>
public interface IReadOnlyWater
{
    int DepthMm(int x, int z);

    /// <summary>
    /// Flow last step through one of the cell's four outgoing pipes, in mm over one cell (DEV-01 overlay).
    /// Pipes: <see cref="WaterPipe.PlusX"/>, <see cref="WaterPipe.MinusX"/>, <see cref="WaterPipe.PlusZ"/>, <see cref="WaterPipe.MinusZ"/>.
    /// </summary>
    int FlowMm(int x, int z, WaterPipe pipe);

    /// <summary>All water added by the source, ever, in mm over one cell.</summary>
    long AddedMm { get; }

    /// <summary>All water that has run off the drain edge, ever.</summary>
    long DrainedMm { get; }

    /// <summary>Water on the map now.</summary>
    long TotalMm { get; }
}

/// <summary>A cell's outgoing pipes, in the water system's own order. +x is downstream; off the +x edge is the drain.</summary>
public enum WaterPipe
{
    PlusX = 0,
    MinusX = 1,
    PlusZ = 2,
    MinusZ = 3,
}
