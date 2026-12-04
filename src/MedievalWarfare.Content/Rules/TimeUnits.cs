namespace MedievalWarfare.Content.Rules;

/// <summary>The unit of the <c>TIME</c> column of the unit and building tables in real time at the default
/// game speed. Measured in the engine: a peasant (TIME 8) is trained every 9.99 s and one builder raises a lumber
/// mill (TIME 30) at a rate that completes it in 37.45 s, both 1.25 s per unit (). Research times
/// (the <c>technologies</c> table/the <c>upgrades</c> table <c>time</c>) are written in milliseconds and stay unscaled until a
/// research timing is measured: if the factor is the engine's game clock rather than the column's unit, they need
/// it too.
/// </summary>
public static class TimeUnits
{
    /// <summary>Milliseconds per <c>TIME</c> unit.</summary>
    public const int MsPerTimeUnit = 1250;
}
