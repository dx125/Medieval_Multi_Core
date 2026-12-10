using System;
using System.IO;
using MedievalWarfare.Content.Compiled;
using MedievalWarfare.Content.Rules;
using MedievalWarfare.Game.Campaigns;
using MedievalWarfare.Game.Session;
using Xunit;

namespace MedievalWarfare.Game.Tests;

/// <summary>Save games of every single player game, the library and the save and load screens.</summary>
public sealed class SaveLibraryTests : IDisposable
{
    private static readonly Lazy<Ruleset> Rules = new(() => SyntheticContent.CompileRuleset());
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "mw-saves-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
