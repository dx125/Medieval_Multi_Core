using System;
using System.IO;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Game.Session;

namespace MedievalWarfare.Tools.Cli.Commands;

/// <summary>The ruleset and computer-player plan a command runs matches with: the synthetic tables and the default plan.</summary>
internal sealed record MatchContent(Ruleset Ruleset, SkirmishAi Ai, string Description)
{
    /// <summary>Loads the content.</summary>
    /// <exception cref="RulesException">The rules do not compile.</exception>
    public static MatchContent Load() => new(SyntheticContent.CompileRuleset(), SkirmishAi.Default, "synthetic tables, default plan");

    /// <summary>Largest replay, report or snapshot file the commands read.</summary>
    public const long MaxInputBytes = 1L << 30;

    /// <summary>Reads a file after checking its size against <see cref="MaxInputBytes"/>.</summary>
    /// <exception cref="InvalidDataException">The file is too large.</exception>
    public static byte[] ReadBounded(string path)
    {
        long length = new FileInfo(path).Length;
        return length <= MaxInputBytes ? File.ReadAllBytes(path) : throw new InvalidDataException($"{path} is {length} bytes, more than {MaxInputBytes}.");
    }
}
