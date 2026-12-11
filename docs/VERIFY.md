# What to verify

This repository was prepared in an environment that has **no .NET SDK**, so nothing in it has been built or run since the
changes listed below. Treat every item as unverified until it is ticked, and record results at the bottom.

## What changed in the code

1. Removed files: `Game/Campaigns/CampaignAutoplay.cs`, `DemoCampaign.cs`, `SaveLibrary.cs`;
   `Tools.Cli/Commands/CampaignCommand.cs`; tests `Game.Tests/CampaignTests.cs`, `Game.Tests/SolverGoalTests.cs`,
   `Tools.Cli.Tests/CampaignCommandTests.cs`.
2. Edited: `Tools.Cli/CliApp.cs` (the `campaign` row), `Tools.Cli.Tests/CliAppTests.cs` (the expected command list),
   `Game.Tests/ScenarioMatchTests.cs` (one test removed), `Architecture.Tests/CivilizationKeyTests.cs` (two entries
   removed from the ratchet table), `.gitignore`.
3. Everything else is documentation.

The removal was checked by searching the whole repository for every type that the removed files declared; no use
remained. A compiler may still find something a search cannot.

## 1. Restore, build, test

```
dotnet --list-sdks                  # an 8.0.x SDK must be listed (global.json allows 8.0.x feature bands only)
scripts/pack-offline.sh             # needs internet; creates offline/packages (pwsh scripts/pack-offline.ps1 on Windows)
export NUGET_PACKAGES="$PWD/.nuget-cache"
dotnet restore MedievalWarfare.sln
dotnet build MedievalWarfare.sln -c Release
dotnet test MedievalWarfare.sln -c Release --no-build
```

Check that the feed is complete before the work moves to a machine without a network:

```
python3 scripts/check-offline-feed.py     # every package and every net8.0 dependency must be in offline/packages
scripts/check-licenses.sh                 # every package must carry a permitted licence
```

The feed must hold `Microsoft.Data.Sqlite` and the SQLitePCLRaw packages with the native SQLite library (they are restored
through `tools/offline/OfflineExtras.csproj`, which `scripts/pack-offline.*` handles). When the first check names a missing
package, run `scripts/pack-offline.sh` again on a machine with a network and commit the new files in `offline/packages`.

Expected: the build has no errors and no analyzer errors (the determinism analyzers are errors); all tests pass.
The number of tests is lower than before the cut by the tests that were removed; record the new total here:
`____ passed, 0 failed`.

If the build fails, the likeliest places are: `CliApp.cs` (the `Commands` array), the test files listed above,
and any file that used a type of the three removed source files.

If a test fails with a determinism hash: that is a real finding, because no simulation code was changed. Report which
golden changed.

## 2. Architecture tests

`Architecture.Tests` check dependency rules and the civilization-key ratchet. After the removal the ratchet table must
agree with the files: if `CivilizationKeyTests` reports a count, a file that was in the table and is gone, or a file
that is not in the table, adjust the table and note the change here.

## 3. Multiplayer by hand

```
dotnet run --project src/MedievalWarfare.Server -c Release -- --help
dotnet run --project src/MedievalWarfare.Server -c Release -- --http-host localhost
curl http://localhost:8080/healthz
curl http://localhost:8080/lobbies
curl http://localhost:8080/metrics
```

- [ ] The server starts and prints its ports; `/healthz` answers; `/lobbies` is an empty list; `/metrics` has counters.
- [ ] `mw soak` (options in `ServerOptions` and in the soak source) completes a few matches with no desync.
- [ ] `mw bench --expect-hash <hash>` with the hash from the golden test passes.
- [ ] `mw replay record` then `mw replay verify` on the produced file ends with success.
- [ ] `mw --help` no longer lists `campaign`.

## Results log

| Date | Machine / OS | Section | Result |
|---|---|---|---|
| | | | |
