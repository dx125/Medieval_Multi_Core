using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using MedievalWarfare.Core.Hashing;

namespace MedievalWarfare.AI.Runtime;

/// <summary>
/// Builds an <see cref="AiProgram"/> in code: a list of rules, in evaluation order, grouped in blocks. A rule has
/// conditions (all must hold) and actions (what the player pursues or does while they hold). A <c>critical</c> rule that
/// does not hold skips the rest of its block. Names are interned in order of first use, so the same calls always give the
/// same program and hash.
/// </summary>
public sealed class AiProgramBuilder
{
    private readonly string _name;
    private readonly List<MutableRule> _rules = [];
    private readonly List<AiConditionCode> _conditions = [];
    private readonly List<AiActionCode> _actions = [];
    private readonly Interner _symbols = new();
    private readonly Interner _flags = new();
    private readonly Interner _ruleNames = new();
    private readonly Interner _texts = new(caseSensitive: true);
    private readonly Interner _civilizations = new();
    private readonly List<List<int>> _rulesByName = [];
    private List<int> _block = [];

    /// <summary>Starts a plan.</summary>
    /// <param name="name">The plan's name.</param>
    public AiProgramBuilder(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        _name = name;
    }

    /// <summary>Adds a rule built by <paramref name="define"/>.</summary>
    public AiProgramBuilder Rule(Action<AiRuleBuilder> define)
    {
        ArgumentNullException.ThrowIfNull(define);
        var rule = new AiRuleBuilder(this);
        define(rule);
        Commit(rule);
        return this;
    }

    /// <summary>Adds a block: a critical rule inside it that does not hold skips only the rest of the block.</summary>
    public AiProgramBuilder Block(Action<AiProgramBuilder> define)
    {
        ArgumentNullException.ThrowIfNull(define);
        List<int> outer = _block;
        _block = [];
        define(this);
        Close(_block);
        _block = outer;
        return this;
    }

    /// <summary>Compiles the plan. The builder can be reused to add more rules; each call builds a new program.</summary>
    public AiProgram Build()
    {
        var closed = new List<int>(_block);
        Close(closed);
        var rules = ImmutableArray.CreateBuilder<AiRuleCode>(_rules.Count);
        foreach (MutableRule r in _rules)
        {
            rules.Add(new AiRuleCode(r.BlockEnd, r.FirstCondition, r.ConditionCount, r.FirstAction, r.ActionCount, r.Name, r.Critical));
        }

        var byName = ImmutableArray.CreateBuilder<ImmutableArray<int>>(_rulesByName.Count);
        foreach (List<int> list in _rulesByName)
        {
            byName.Add([.. list]);
        }

        ImmutableArray<AiRuleCode> code = rules.MoveToImmutable();
        return new AiProgram(
            _name,
            code,
            [.. _conditions],
            [.. _actions],
            _symbols.ToImmutable(),
            _flags.ToImmutable(),
            _ruleNames.ToImmutable(),
            byName.MoveToImmutable(),
            _texts.ToImmutable(),
            _civilizations.ToImmutable(),
            Hash(code));
    }

    internal int Symbol(string name) => _symbols.Intern(name);

    internal int Flag(string name) => _flags.Intern(name);

    internal int Text(string text) => _texts.Intern(text);

    internal int Civilization(string name) => _civilizations.Intern(name);

    internal int RuleName(string name)
    {
        int id = _ruleNames.Intern(name);
        while (_rulesByName.Count <= id)
        {
            _rulesByName.Add([]);
        }

        return id;
    }

    private void Commit(AiRuleBuilder rule)
    {
        int index = _rules.Count;
        int firstCondition = _conditions.Count;
        int firstAction = _actions.Count;
        _conditions.AddRange(rule.Conditions);
        _actions.AddRange(rule.Actions);
        int name = -1;
        if (rule.RuleName is { } ruleName)
        {
            name = RuleName(ruleName);
            _rulesByName[name].Add(index);
        }

        _rules.Add(new MutableRule
        {
            Critical = rule.IsCritical,
            Name = name,
            FirstCondition = firstCondition,
            ConditionCount = rule.Conditions.Count,
            FirstAction = firstAction,
            ActionCount = rule.Actions.Count,
        });
        _block.Add(index);
    }

    // The rules directly in a block jump to the block's end when a critical one fails.
    private void Close(List<int> block)
    {
        int end = _rules.Count;
        foreach (int index in block)
        {
            MutableRule r = _rules[index];
            r.BlockEnd = end;
            _rules[index] = r;
        }
    }

    private ulong Hash(ImmutableArray<AiRuleCode> rules)
    {
        var h = new StateHasher();
        h.Add(0x41495047).Add(rules.Length);
        foreach (AiRuleCode r in rules)
        {
            h.Add(r.BlockEnd).Add(r.FirstCondition).Add(r.ConditionCount).Add(r.FirstAction).Add(r.ActionCount).Add(r.Name).Add(r.Critical);
        }

        h.Add(_conditions.Count);
        foreach (AiConditionCode c in _conditions)
        {
            h.Add((byte)c.Op).Add(c.Negated).Add(c.Percent).Add(c.Operand).Add(c.Number);
        }

        h.Add(_actions.Count);
        foreach (AiActionCode a in _actions)
        {
            h.Add((byte)a.Op).Add(a.Operand).Add(a.Number).Add(a.Percent);
        }

        _symbols.AppendTo(h);
        _flags.AppendTo(h);
        _ruleNames.AppendTo(h);
        _texts.AppendTo(h);
        _civilizations.AppendTo(h);
        return h.GetCurrentHash();
    }

    private struct MutableRule
    {
        public int BlockEnd;
        public int FirstCondition;
        public int ConditionCount;
        public int FirstAction;
        public int ActionCount;
        public int Name;
        public bool Critical;
    }

    // Interns names in order of first appearance; keys are lower-cased unless asked otherwise.
    private sealed class Interner(bool caseSensitive = false)
    {
        private readonly Dictionary<string, int> _ids = new(StringComparer.Ordinal);
        private readonly List<string> _names = [];

        public int Intern(string name)
        {
            string key = caseSensitive ? name : name.ToLowerInvariant();
            if (!_ids.TryGetValue(key, out int id))
            {
                id = _names.Count;
                _ids[key] = id;
                _names.Add(key);
            }

            return id;
        }

        public ImmutableArray<string> ToImmutable() => [.. _names];

        public void AppendTo(StateHasher h)
        {
            h.Add(_names.Count);
            foreach (string n in _names)
            {
                h.Add(n.Length);
                foreach (char c in n)
                {
                    h.Add((int)c);
                }
            }
        }
    }
}

/// <summary>One rule being defined: its conditions and actions, in order.</summary>
public sealed class AiRuleBuilder
{
    private readonly AiProgramBuilder _owner;

    internal AiRuleBuilder(AiProgramBuilder owner) => _owner = owner;

    internal List<AiConditionCode> Conditions { get; } = [];

    internal List<AiActionCode> Actions { get; } = [];

    internal bool IsCritical { get; private set; }

    internal string? RuleName { get; private set; }

    /// <summary>The rule gates the rest of its block: while it does not hold, later rules of the block are skipped.</summary>
    public AiRuleBuilder Critical()
    {
        IsCritical = true;
        return this;
    }

    /// <summary>Names the rule so other rules can <see cref="Forget"/> it.</summary>
    public AiRuleBuilder Named(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        RuleName = name;
        return this;
    }

    /// <summary>Holds while the player owns at least <paramref name="number"/> of <paramref name="symbol"/> (an object class, a
    /// resource, <c>units</c> or a technology); with <paramref name="percent"/> the number is a share of the own units.</summary>
    public AiRuleBuilder WhenOwn(string symbol, int number = 1, bool percent = false, bool negated = false)
        => Add(new AiConditionCode(AiConditionOp.Count, negated, percent, _owner.Symbol(symbol), number));

    /// <summary>Holds while the enemies have at least <paramref name="number"/> of <paramref name="symbol"/>.</summary>
    public AiRuleBuilder WhenEnemyHas(string symbol, int number = 1, bool percent = false, bool negated = false)
        => Add(new AiConditionCode(AiConditionOp.EnemyCount, negated, percent, _owner.Symbol(symbol), number));

    /// <summary>Holds while flag <paramref name="flag"/> is set.</summary>
    public AiRuleBuilder WhenFlag(string flag, bool negated = false)
        => Add(new AiConditionCode(AiConditionOp.Flag, negated, false, _owner.Flag(flag), 0));

    /// <summary>Holds with probability <paramref name="percent"/> % each time it is checked.</summary>
    public AiRuleBuilder WhenChance(int percent, bool negated = false)
        => Add(new AiConditionCode(AiConditionOp.Random, negated, true, 0, percent));

    /// <summary>Holds once the game has run at least <paramref name="milliseconds"/> ms.</summary>
    public AiRuleBuilder WhenTimeAtLeast(int milliseconds, bool negated = false)
        => Add(new AiConditionCode(AiConditionOp.Time, negated, false, 0, milliseconds));

    /// <summary>Holds on difficulty <c>easy</c>, <c>normal</c> or <c>hard</c>.</summary>
    public AiRuleBuilder WhenDifficulty(string level, bool negated = false)
    {
        int code = level.ToLowerInvariant() switch { "easy" => 0, "normal" => 1, "hard" => 2, _ => -1 };
        return Add(new AiConditionCode(AiConditionOp.Difficulty, negated, false, code, 0));
    }

    /// <summary>Holds when the player's civilization is <paramref name="civilization"/>.</summary>
    public AiRuleBuilder WhenCivilization(string civilization, bool negated = false)
        => Add(new AiConditionCode(AiConditionOp.Civilization, negated, false, _owner.Civilization(civilization), 0));

    /// <summary>While the rule holds, the player pursues <paramref name="number"/> of <paramref name="symbol"/>; no number means
    /// one more than it has; with <paramref name="percent"/> the number is a share of its units.</summary>
    public AiRuleBuilder Have(string symbol, int number = -1, bool percent = false)
        => Add(new AiActionCode(AiActionOp.Goal, _owner.Symbol(symbol), number, percent));

    /// <summary>Sets a flag when the rule holds.</summary>
    public AiRuleBuilder SetFlag(string flag) => Add(new AiActionCode(AiActionOp.SetFlag, _owner.Flag(flag), -1, false));

    /// <summary>Clears a flag when the rule holds.</summary>
    public AiRuleBuilder ClearFlag(string flag) => Add(new AiActionCode(AiActionOp.ClearFlag, _owner.Flag(flag), -1, false));

    /// <summary>Disables every rule named <paramref name="ruleName"/>.</summary>
    public AiRuleBuilder Forget(string ruleName) => Add(new AiActionCode(AiActionOp.Forget, _owner.RuleName(ruleName), -1, false));

    /// <summary>Disables this rule once it has held.</summary>
    public AiRuleBuilder ForgetThis() => Add(new AiActionCode(AiActionOp.ForgetThis, -1, -1, false));

    /// <summary>Posts a chat message when the rule becomes active.</summary>
    public AiRuleBuilder Say(string text) => Add(new AiActionCode(AiActionOp.Say, _owner.Text(text), -1, false));

    private AiRuleBuilder Add(AiConditionCode code)
    {
        Conditions.Add(code);
        return this;
    }

    private AiRuleBuilder Add(AiActionCode code)
    {
        Actions.Add(code);
        return this;
    }
}
