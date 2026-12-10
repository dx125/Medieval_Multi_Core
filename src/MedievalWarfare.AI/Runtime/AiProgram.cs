using System.Collections.Immutable;

namespace MedievalWarfare.AI.Runtime;

/// <summary>What a compiled condition tests.</summary>
public enum AiConditionOp : byte
{
    /// <summary>Own count of a symbol (object class, resource, <c>units</c>, technology) at least N (or at least N % of the own units).</summary>
    Count = 1,

    /// <summary>The enemies' count of an object class (or their units) at least N (or at least N % of their units).</summary>
    EnemyCount = 2,

    /// <summary>A flag is set.</summary>
    Flag = 3,

    /// <summary>True with probability N % (one draw from the player's <c>ai[p]</c> stream).</summary>
    Random = 4,

    /// <summary>Game time at least N ms.</summary>
    Time = 5,

    /// <summary>The player's difficulty is operand (0 easy, 1 normal, 2 hard; -1 = invalid, always false).</summary>
    Difficulty = 6,

    /// <summary>The player's civilization is <see cref="AiProgram.Civilizations"/>[operand].</summary>
    Civilization = 7,
}

/// <summary>One compiled condition.</summary>
/// <param name="Op">What it tests.</param>
/// <param name="Negated">The test is inverted.</param>
/// <param name="Percent">The number is a percentage.</param>
/// <param name="Operand">Symbol, flag, difficulty or civilization index.</param>
/// <param name="Number">The number (1 when a count was omitted, 0 when a number was missing).</param>
public readonly record struct AiConditionCode(AiConditionOp Op, bool Negated, bool Percent, int Operand, int Number);

/// <summary>What a compiled action does when its rule is active.</summary>
public enum AiActionOp : byte
{
    /// <summary>Pursue goal symbol operand: N objects (or N % of the units), N of a resource, a technology or a pseudo-object.</summary>
    Goal = 1,

    /// <summary>Set flag operand.</summary>
    SetFlag = 2,

    /// <summary>Clear flag operand.</summary>
    ClearFlag = 3,

    /// <summary>Disable every rule named <see cref="AiProgram.RuleNames"/>[operand].</summary>
    Forget = 4,

    /// <summary>Disable this rule.</summary>
    ForgetThis = 5,

    /// <summary>Post chat message <see cref="AiProgram.Texts"/>[operand] (when the rule becomes active).</summary>
    Say = 6,
}

/// <summary>One compiled action.</summary>
/// <param name="Op">What it does.</param>
/// <param name="Operand">Symbol, flag, rule-name or text index.</param>
/// <param name="Number">The goal's number, or -1 when omitted.</param>
/// <param name="Percent">The goal's number is a percentage.</param>
public readonly record struct AiActionCode(AiActionOp Op, int Operand, int Number, bool Percent);

/// <summary>One compiled rule.</summary>
/// <param name="BlockEnd">The rule index just after the rule's block: where a failing <c>critical</c> rule jumps.</param>
/// <param name="FirstCondition">Index of its first condition in <see cref="AiProgram.Conditions"/>.</param>
/// <param name="ConditionCount">Number of conditions (0 = always active).</param>
/// <param name="FirstAction">Index of its first action in <see cref="AiProgram.Actions"/>.</param>
/// <param name="ActionCount">Number of actions.</param>
/// <param name="Name">Index into <see cref="AiProgram.RuleNames"/>, or -1.</param>
/// <param name="Critical">Whether it gates the rest of its block.</param>
public readonly record struct AiRuleCode(int BlockEnd, int FirstCondition, int ConditionCount, int FirstAction, int ActionCount, int Name, bool Critical);

/// <summary>
/// A computer player's plan compiled to a flat rule array (built with <see cref="AiProgramBuilder"/>). Ruleset-independent
/// and immutable: one program serves every computer player that uses the plan; names are bound per ruleset and
/// civilization by <see cref="AiBinding"/>. Tables are in order of first appearance, so equal plans give equal programs
/// and hashes.
/// </summary>
public sealed class AiProgram
{
    internal AiProgram(
        string name,
        ImmutableArray<AiRuleCode> rules,
        ImmutableArray<AiConditionCode> conditions,
        ImmutableArray<AiActionCode> actions,
        ImmutableArray<string> symbols,
        ImmutableArray<string> flags,
        ImmutableArray<string> ruleNames,
        ImmutableArray<ImmutableArray<int>> rulesByName,
        ImmutableArray<string> texts,
        ImmutableArray<string> civilizations,
        ulong contentHash)
    {
        Name = name;
        Rules = rules;
        Conditions = conditions;
        Actions = actions;
        Symbols = symbols;
        Flags = flags;
        RuleNames = ruleNames;
        RulesByName = rulesByName;
        Texts = texts;
        Civilizations = civilizations;
        ContentHash = contentHash;
    }

    /// <summary>The plan's name.</summary>
    public string Name { get; }

    /// <summary>The rules in evaluation order.</summary>
    public ImmutableArray<AiRuleCode> Rules { get; }

    /// <summary>All conditions; a rule owns a contiguous range.</summary>
    public ImmutableArray<AiConditionCode> Conditions { get; }

    /// <summary>All actions in order per rule; a rule owns a contiguous range.</summary>
    public ImmutableArray<AiActionCode> Actions { get; }

    /// <summary>Object, resource, technology and pseudo-object names (lower case).</summary>
    public ImmutableArray<string> Symbols { get; }

    /// <summary>Flag names (case-insensitive: interned lower case).</summary>
    public ImmutableArray<string> Flags { get; }

    /// <summary>Rule names (lower case).</summary>
    public ImmutableArray<string> RuleNames { get; }

    /// <summary>The rule indices carrying each rule name.</summary>
    public ImmutableArray<ImmutableArray<int>> RulesByName { get; }

    /// <summary>Chat texts of <c>say</c> actions.</summary>
    public ImmutableArray<string> Texts { get; }

    /// <summary>Civilization names used by civilization conditions (lower case).</summary>
    public ImmutableArray<string> Civilizations { get; }

    /// <summary>xxHash64 of the compiled code and tables: AI state in a snapshot is only valid for the same program.</summary>
    public ulong ContentHash { get; }
}
