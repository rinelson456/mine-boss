namespace MineBoss.Sim;

/// <summary>Virtual-pipes water tuning (WAT-01), from data/water.json. Integers only, so tuning can't add float drift.</summary>
/// <param name="SourceInflowMmPerStep">Water added to each creek source cell per step. 1 mm on a 1 m cell is 1 L.</param>
/// <param name="DampingPermille">
/// Share of last step's pipe flow kept this step (retention, so lower means more damping). Momentum
/// lets water run down a channel; too high and pools slosh for a long time.
/// </param>
/// <param name="GainPermille">
/// Flow added per mm of surface-height difference. Too low and the creek piles up to carry its inflow;
/// too high and cells overshoot and the surface rings.
/// </param>
/// <param name="WarmupSteps">Steps run when a world is created, so a new game starts with the creek already flowing.</param>
public sealed record WaterSettings(int SourceInflowMmPerStep, int DampingPermille, int GainPermille, int WarmupSteps);
