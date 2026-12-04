using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MedievalWarfare.Core;
using Xunit;

namespace MedievalWarfare.Architecture.Tests;

/// <summary>
/// The determinism-critical assemblies of must opt into MedievalWarfare.Analyzers. Checked on the compiled
/// assemblies, so it does not matter where in the project (or in an imported file) the MSBuild property is set.
/// </summary>
public class DeterminismOptInTests
{
    /// <summary>Assembly name to (has [MedievalWarfareDeterministic], has [MedievalWarfareNoIO]).</summary>
    public static readonly Dictionary<string, (bool Deterministic, bool NoIO)> Expected = new(StringComparer.Ordinal)
    {
        ["MedievalWarfare.Core"] = (true, false),
        ["MedievalWarfare.Content"] = (true, false),
        ["MedievalWarfare.Sim"] = (true, true),
        ["MedievalWarfare.Scripting"] = (true, true),
        ["MedievalWarfare.AI"] = (true, true),
        ["MedievalWarfare.Replay"] = (true, false),
        ["MedievalWarfare.Net"] = (false, false),
        ["MedievalWarfare.Game"] = (false, false),
        ["MedievalWarfare.Server"] = (false, false),
        ["mw"] = (false, false),
    };

    public static TheoryData<string> Assemblies() => new(Expected.Keys.Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(Assemblies))]
    public void Compiled_assembly_carries_the_expected_markers(string assemblyName)
    {
        Assembly assembly = Assembly.Load(new AssemblyName(assemblyName));
        (bool deterministic, bool noIO) = Expected[assemblyName];
        Assert.Equal(deterministic, assembly.GetCustomAttribute<MedievalWarfareDeterministicAttribute>() is not null);
        Assert.Equal(noIO, assembly.GetCustomAttribute<MedievalWarfareNoIOAttribute>() is not null);
    }

    [Fact]
    public void Every_compiled_source_assembly_has_an_expectation()
    {
        // The analyzer is not a runtime assembly; mw is
        // MedievalWarfare.Tools.Cli.
        foreach (string name in DependencyRulesTests.Allowed.Keys.Except(["MedievalWarfare.Analyzers", "MedievalWarfare.Tools.Cli"]).Append("mw"))
        {
            Assert.True(Expected.ContainsKey(name), $"{name} has no determinism expectation.");
        }
    }
}
