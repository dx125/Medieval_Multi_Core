# MedievalWarfare

MedievalWarfare is a deterministic real-time-strategy simulation core written in C# for .NET 8. It has no graphics,
no audio and no game engine. One match is a function of its settings, its map, its ruleset and the commands the
players issue: the same inputs give the same state hash on every machine and every run.

What is in it:

* fixed-point numerics, seeded random streams and a state hasher (`MedievalWarfare.Core`);
* a world of entities and components, a fixed 17-step tick pipeline, commands, pathfinding and movement, combat,
  economy, production and research, magic, trade, ships, visibility, victory rules, snapshots (`MedievalWarfare.Sim`);
* a rules compiler that turns YAML rules and data tables into an immutable ruleset, a virtual file system, content
  packages and a random-map generator (`MedievalWarfare.Content`);
* a scenario engine with triggers, rules and an integer expression language (`MedievalWarfare.Scripting`);
* a rule-based computer player (`MedievalWarfare.AI`);
* lockstep networking over UDP with a relay and lobby service, a LAN host and desync detection
  (`MedievalWarfare.Net`, `MedievalWarfare.Server`);
* replays that re-simulate and verify themselves (`MedievalWarfare.Replay`);
* a headless session layer (matches, saves, campaigns, multiplayer drivers) (`MedievalWarfare.Game`);
* Roslyn analyzers that enforce the determinism rules at compile time (`MedievalWarfare.Analyzers`);
* the `mw` command-line tool (`MedievalWarfare.Tools.Cli`).

All game data in the repository is invented: unit, building and technology names, costs, hit points and every other
number. See [docs/KNOWN_LIMITATIONS.md](docs/KNOWN_LIMITATIONS.md) for what is and is not there.

## Requirements

* The .NET 8 SDK (8.0.100 or a later 8.0.x feature band). `global.json` pins the major version and rolls forward within
  it. Later SDK majors are not supported.
* Nothing else. The repository builds and tests without network access once the offline package feed is in place.

## Offline restore, build and test

NuGet is configured to read one local feed, `offline/packages` (see `NuGet.config`). The feed is not in git; it travels
with the source archive. On a machine that has network access it is created with:

```sh
scripts/pack-offline.sh          # or: pwsh scripts/pack-offline.ps1
```

The script restores every project into an isolated package cache and copies each `.nupkg` it used to
`offline/packages`. After that, with the network off:

```sh
export NUGET_PACKAGES="$PWD/.nuget-cache"      # any empty folder; keeps the machine's own cache out of the picture
dotnet restore MedievalWarfare.sln
dotnet build MedievalWarfare.sln -c Release
dotnet test MedievalWarfare.sln -c Release --no-build
```

`scripts/check-licenses.sh` lists the license of every package in the feed and fails on any that is not MIT,
Apache-2.0, BSD-2-Clause, BSD-3-Clause or ISC.

The unit tests need a few minutes on four cores. The soak and the benchmarks are not part of `dotnet test`; they run
only when asked for (below).

## The `mw` tool

```sh
dotnet run --project src/MedievalWarfare.Tools.Cli -c Release -- <command> [options]
```

| Command | What it does |
|---|---|
| `mw bench [options]` | Runs a synthetic simulation headless and reports tick-time percentiles, allocations and the final state hash. `--expect-hash` makes a wrong hash an error. |
| `mw mapgen [options]` | Generates a random map; `--out <dir>` writes a debug dump, a JSON summary and a PNG preview. |
| `mw campaign run --demo` | Plays the built-in demo campaign headless with the scripted solver. |
| `mw replay verify\|record\|info` | Re-simulates replays and checks every stored hash, records a computer-player match, shows a replay header. |
| `mw desync diff\|extract` | Component-by-component diff of two snapshots or a desync report. |
| `mw soak [options]` | Multiplayer soak: matches through a real relay on loopback with impaired UDP and disconnects. |

`dotnet test` does not run the soak or the benchmark suite (`tests/MedievalWarfare.Benchmarks`, BenchmarkDotNet);
start them by hand.

## Layout

```
src/
  MedievalWarfare.Core         numerics, ids, RNG streams, hashing, binary buffers
  MedievalWarfare.Analyzers    determinism and culture analyzers (MWD001-MWD006, MWC001)
  MedievalWarfare.Content      VFS, packages, rules compiler, compiled ruleset and map types, map generator
  MedievalWarfare.Sim          world, systems, commands, pathfinding, snapshots
  MedievalWarfare.Scripting    scenario trigger engine and expression language
  MedievalWarfare.AI           computer player: plan builder, rule engine, executors
  MedievalWarfare.Net          lockstep client, relay and lobby, wire protocol, LAN discovery
  MedievalWarfare.Replay       replay format, recorder, verifier
  MedievalWarfare.Game         headless session layer: matches, saves, campaigns, multiplayer
  MedievalWarfare.Server       relay and lobby service host
  MedievalWarfare.Tools.Cli    the mw tool
content/engine/rules           built-in rulesets (base.yaml, variant.yaml)
tests/                         unit, determinism, architecture and integration tests; benchmark suite
tools/ci                       repository guard scripts
tools/MedievalWarfare.Tools.LutGen   generator of the trigonometry tables
scripts/                       offline package feed and license check
docs/                          architecture, decisions, known limitations
```

## License

MIT. See [LICENSE](LICENSE).
