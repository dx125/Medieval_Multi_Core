using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace MedievalWarfare.Architecture.Tests;

/// <summary>Code review 2026-10 (item 16, rules as data): which civilizations exist, which type is a kingdom's seat
/// and what a type is called are the ruleset's. Code that spells a civilization key (<c>"west"</c>,
/// <c>"south.castle"</c>), an race name (<c>"Western"</c>) or a type by its key suffix (<c>".castle"</c>,
/// <c>".peon"</c>) is what a mod with a fourth civilization trips over.
/// </summary>
public class CivilizationKeyTests
{
    // The files that still spell them, with how many lines each: a ratchet. A new file, or more lines in a listed one,
    // fails; fewer lines fail too, until the count here is lowered, so the list only shrinks.
    private static readonly Dictionary<string, int> Known = new(StringComparer.Ordinal)
    {
        // The default computer-player plan names the cultures of the base ruleset.
        ["src/MedievalWarfare.AI/Plans/DefaultPlan.cs"] = 6,

        // Test, bench and demo scenarios that build their maps by key.
        ["src/MedievalWarfare.AI/Scenarios/AiSkirmishScenario.cs"] = 1,
        ["src/MedievalWarfare.Sim/Scenarios/GameplayScenario.cs"] = 20,
        ["src/MedievalWarfare.Sim/Scenarios/GameplayScenario.CombatMagic.cs"] = 4,
        ["src/MedievalWarfare.Game/Campaigns/DemoCampaign.cs"] = 14,
        ["src/MedievalWarfare.Game/Campaigns/CampaignAutoplay.cs"] = 1,

        // Defaults and fallbacks with no ruleset at hand, and the client's per-civilization art (review doc: remaining).
        ["src/MedievalWarfare.Game/Session/MatchDescriptor.cs"] = 1,
    };

    private static readonly Regex Spelling = new(
        "\"(?:(?:west|south|east)(?:\\.[a-z_0-9]*)?|\\.(?:castle|peon)|western|southern|eastern)\"|\\}\\.(?:castle|peon)\"",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [Fact]
    public void Sim_game_and_ai_do_not_spell_civilization_keys_beyond_the_known_list()
    {
        var found = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (string project in new[] { "MedievalWarfare.Sim", "MedievalWarfare.Game", "MedievalWarfare.AI" })
        {
            string dir = Path.Combine(RepositoryPaths.Root, "src", project);
            foreach (string file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                string sep = Path.DirectorySeparatorChar.ToString();
                if (file.Contains(sep + "obj" + sep, StringComparison.Ordinal) || file.Contains(sep + "bin" + sep, StringComparison.Ordinal))
                {
                    continue;
                }

                int lines = File.ReadLines(file).Count(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal) && Spelling.IsMatch(l));
                if (lines > 0)
                {
                    found[Path.GetRelativePath(RepositoryPaths.Root, file).Replace('\\', '/')] = lines;
                }
            }
        }

        var problems = new List<string>();
        foreach ((string file, int lines) in found)
        {
            if (!Known.TryGetValue(file, out int known))
            {
                problems.Add($"{file}: {lines} line(s) spell a civilization or a type key; ask the ruleset (Civilizations, CanFoundKingdom, SeatTypeId, traits)");
            }
            else if (lines != known)
            {
                problems.Add($"{file}: {lines} line(s), the list says {known}; " + (lines > known ? "ask the ruleset instead" : "lower the count in CivilizationKeyTests"));
            }
        }

        problems.AddRange(Known.Keys.Where(k => !found.ContainsKey(k)).Select(k => $"{k}: no longer spells any; remove it from CivilizationKeyTests"));
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void The_pattern_catches_keys_names_and_suffixes_but_not_other_words()
    {
        Assert.Matches(Spelling, "SlotChoice(\"west\", 0)");
        Assert.Matches(Spelling, "EntityTypeId(\"south.castle\")");
        Assert.Matches(Spelling, "civ + \".castle\"");
        Assert.Matches(Spelling, "\"Western\" => \"west\"");
        Assert.Matches(Spelling, "$\"{civ}.castle\""); // review of #211: interpolation went past the pattern
        Assert.Matches(Spelling, "$\"{player.Civilization}.peon\"");
        Assert.DoesNotMatch(Spelling, "$\"{civ}.castles\"");
        Assert.DoesNotMatch(Spelling, "\"europe\"");
        Assert.DoesNotMatch(Spelling, "\"common.res_gold\"");
        Assert.DoesNotMatch(Spelling, "\"castle\"");
    }
}
