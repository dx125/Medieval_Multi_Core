namespace MedievalWarfare.Game.Session;

/// <summary>Bits of <see cref="GameFrame.TileFlags"/>: what coast and bridge placements need to know about a tile.</summary>
public static class TileFlags
{
    /// <summary>Ships can sail the tile.</summary>
    public const byte Water = 1;

    /// <summary>Land units can walk the tile.</summary>
    public const byte Land = 2;

    /// <summary>The tile has no cliff, blocker or bridge.</summary>
    public const byte Free = 4;

    /// <summary>A wall piece stands on the tile.</summary>
    public const byte Wall = 8;

    /// <summary>Only walls stand on the tile, and no walkable footprint covers it.</summary>
    public const byte Clear = 16;
}
