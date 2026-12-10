using System.Reflection;

namespace MedievalWarfare.Game;

/// <summary>Engine identity shown in the client and written into replays and saves later.</summary>
public static class GameInfo
{
    /// <summary>The codename.</summary>
    public const string Codename = "MedievalWarfare";

    /// <summary>The engine version from the assembly's informational version.</summary>
    public static string Version { get; } =
        typeof(GameInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
}
