# Medieval Multi Core

The multiplayer core of a deterministic real-time-strategy game, written in C# for .NET 8. It has no graphics, no
audio and no game engine. One match is a function of its settings, its map, its ruleset and the commands the players
issue: the same inputs give the same state hash on every machine and every run. That property is what makes the
network side simple and checkable: peers exchange commands, never states, and any disagreement is found within ticks.

The repository is aimed at one job: **running online matches** (up to 8 players, computer players as fillers) through
a relay and lobby service, and building the services around that: recorded matches, audits, ratings, matchmaking,
spectators and an operator console. The plan is in [docs/ROADMAP.md](docs/ROADMAP.md).

It grew out of the single-player engine MedievalWarfare; its git history is kept here. What was cut for this repository
and what is still tied to the network path is in [docs/SCOPE.md](docs/SCOPE.md).

## What is in it

| Area | Project | What it does |
|---|---|---|
| Determinism | `MedievalWarfare.Core`, `MedievalWarfare.Analyzers` | Fixed-point numerics, seeded random streams, state hasher; Roslyn analyzers that make determinism violations build errors. |
| Simulation | `MedievalWarfare.Sim` | World, tick pipeline, commands, pathfinding, combat, economy, snapshots. |
| Content | `MedievalWarfare.Content` | Rules compiler (YAML and tables to an immutable ruleset), packages, random-map generator. |
| Networking | `MedievalWarfare.Net` | Lockstep client, relay and lobby, wire protocol, LAN discovery, desync bundles. |
| Server | `MedievalWarfare.Server` | The relay as a process: HTTP status API, metrics, JSON-line logs. |
| Replays | `MedievalWarfare.Replay` | Replay format, recorder, verifier that re-simulates and checks every stored hash. |
| Session | `MedievalWarfare.Game` | Headless match layer: setup, fingerprints, lockstep driver, LAN host, desync reports, replay playback. |
| Bots | `MedievalWarfare.AI` | Rule-based computer player; used to fill empty slots. |
| Scenario data | `MedievalWarfare.Scripting` | Trigger engine for scripted custom maps (still wired into the session; see SCOPE). |
| Tools | `MedievalWarfare.Tools.Cli` | The `mw` tool: bench, mapgen, replay, desync, soak. |

All game data in the repository is invented: unit, building and technology names, costs and every other number.

## Documents

* [docs/MULTIPLAYER.md](docs/MULTIPLAYER.md): how a match runs over the network today, and the target online service.
* [docs/ROADMAP.md](docs/ROADMAP.md): staged plan with a measurable acceptance bar per stage.
* [docs/SCOPE.md](docs/SCOPE.md): what is in scope, what was removed, what is entangled and why.
* [docs/VERIFY.md](docs/VERIFY.md): what has not been run yet, and the checks to do by hand.
* [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md), [docs/DECISIONS.md](docs/DECISIONS.md),
  [docs/KNOWN_LIMITATIONS.md](docs/KNOWN_LIMITATIONS.md): the engine's design, its constraints and its limits.
* [docs/HISTORY.md](docs/HISTORY.md): where the code comes from.

## Requirements

* The .NET 8 SDK (8.0.100 or a later 8.0.x feature band). `global.json` pins the major version and rolls forward within
  it; later SDK majors are not supported.
* Nothing else once the offline package feed is in place.

## Offline restore, build and test

NuGet is configured to read one local feed, `offline/packages` (see `NuGet.config`). The feed is not in git; it travels
with the source archive. On a machine that has network access it is created with:

```sh
scripts/pack-offline.sh          # or: pwsh scripts/pack-offline.ps1
```

After that, with the network off:

```sh
export NUGET_PACKAGES="$PWD/.nuget-cache"      # any empty folder; keeps the machine's own cache out of the picture
dotnet restore MedievalWarfare.sln
dotnet build MedievalWarfare.sln -c Release
dotnet test MedievalWarfare.sln -c Release --no-build
```

`scripts/check-licenses.sh` lists the license of every package in the feed and fails on any that is not MIT,
Apache-2.0, BSD-2-Clause, BSD-3-Clause or ISC.

The unit tests need a few minutes on four cores. The soak and the benchmarks are not part of `dotnet test`.

## Trying the multiplayer path

Everything below runs on one machine over loopback.

```sh
# a relay with a read-only HTTP status API
dotnet run --project src/MedievalWarfare.Server -c Release -- --help

# the commands of the mw tool; `soak` plays matches through a real relay with impaired UDP and disconnects
dotnet run --project src/MedievalWarfare.Tools.Cli -c Release -- --help

# re-simulate a replay and check every stored hash
dotnet run --project src/MedievalWarfare.Tools.Cli -c Release -- replay verify <file.mwrep>
```

## The `mw` tool

```sh
dotnet run --project src/MedievalWarfare.Tools.Cli -c Release -- <command> [options]
```

| Command | What it does |
|---|---|
| `mw bench [options]` | Runs a synthetic simulation headless and reports tick-time percentiles, allocations and the final state hash. `--expect-hash` makes a wrong hash an error. |
| `mw mapgen [options]` | Generates a random map; `--out <dir>` writes a debug dump, a JSON summary and a PNG preview. |
| `mw replay verify\|record\|info` | Re-simulates replays and checks every stored hash, records a computer-player match, shows a replay header. |
| `mw desync diff\|extract` | Component-by-component diff of two snapshots or a desync report. |
| `mw soak [options]` | Multiplayer soak: matches through a real relay on loopback with impaired UDP and disconnects. |

## License

MIT. See [LICENSE](LICENSE).
