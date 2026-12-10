using System;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Content.Vfs;

namespace MedievalWarfare.Game.Session;

/// <summary>Compiles a match's ruleset from the engine defaults and the user's imported base package.
/// </summary>
public static class RulesetLoader
{
    /// <summary>Compiles ruleset <paramref name="name"/> with <paramref name="package"/> mounted over the engine defaults.</summary>
    /// <exception cref="RulesException">The rules do not compile (for <c>base</c>: no imported tables).</exception>
    public static CompiledRuleset Compile(IContentSource package, string name = "base")
    {
        ArgumentNullException.ThrowIfNull(package);
        var vfs = new VirtualFileSystem();
        vfs.Mount(new EngineDefaultsSource());
        vfs.Mount(package);
        return RulesetCompiler.Compile(vfs, name);
    }
}
