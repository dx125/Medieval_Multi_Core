using System;
using MedievalWarfare.AI.Plans;
using MedievalWarfare.AI.Runtime;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Rules;

namespace MedievalWarfare.AI.Tests;

/// <summary>The base ruleset compiled from the synthetic tables and the default computer-player plan.</summary>
internal static class AiFixtures
{
    private static readonly Lazy<Ruleset> LazyBase = new(() => SyntheticContent.CompileRuleset());
    private static readonly Lazy<AiProgram> LazySkirmish = new(DefaultPlan.Create);

    public static Ruleset Base => LazyBase.Value;

    public static AiProgram Skirmish => LazySkirmish.Value;

    /// <summary>A plan defined by <paramref name="define"/>.</summary>
    public static AiProgram Plan(Action<AiProgramBuilder> define, string name = "test")
    {
        var builder = new AiProgramBuilder(name);
        define(builder);
        return builder.Build();
    }
}
