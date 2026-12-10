using System;
using MedievalWarfare.AI.Plans;
using MedievalWarfare.AI.Runtime;

namespace MedievalWarfare.Game.Session;

/// <summary>
/// The plan the computer kingdoms of a match run, resolved behind the Game layer so that a client never sees AI types.
/// Its <see cref="ContentHash"/> is part of the match fingerprint and the replay header: peers must resolve the same
/// program. The base game offers one plan, <see cref="Default"/>.
/// </summary>
public sealed class SkirmishAi
{
    private static readonly Lazy<SkirmishAi> LazyDefault = new(() => new SkirmishAi(DefaultPlan.Create()));

    private SkirmishAi(AiProgram program)
    {
        Program = program;
        Plans = [new AiPlanOption("Default", string.Empty)];
    }

    /// <summary>The plans a player can choose: the match's default (plan <c>""</c>) first.</summary>
    public System.Collections.Generic.IReadOnlyList<AiPlanOption> Plans { get; }

    /// <summary>The default plan.</summary>
    public static SkirmishAi Default => LazyDefault.Value;

    /// <summary>
    /// The AI of <paramref name="plan"/> (an <see cref="AiPlanOption.Plan"/>): the default plan for <c>""</c> and for a
    /// plan that is not offered.
    /// </summary>
    public SkirmishAi ForPlan(string? plan) => this;

    /// <summary>Hash of the compiled program (match fingerprint, replay header, AI snapshot state).</summary>
    public ulong ContentHash => Program.ContentHash;

    /// <summary>The plan's name.</summary>
    public string PlanName => Program.Name;

    internal AiProgram Program { get; }

    /// <summary>The AI difficulty of a lobby difficulty.</summary>
    internal static AiDifficulty ToAi(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => AiDifficulty.Easy,
        Difficulty.Hard => AiDifficulty.Hard,
        _ => AiDifficulty.Normal,
    };
}

/// <summary>A plan a player can choose for a kingdom's computer player.</summary>
/// <param name="Name">The name shown.</param>
/// <param name="Plan">The plan, or <c>""</c> for the match's default.</param>
public sealed record AiPlanOption(string Name, string Plan);
