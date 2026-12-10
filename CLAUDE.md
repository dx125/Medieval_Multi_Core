# Working in this repository

MedievalWarfare is a deterministic real-time-strategy simulation core in C# (.NET 8), without graphics. Read
[README.md](README.md) first, then [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and
[docs/DECISIONS.md](docs/DECISIONS.md). [docs/KNOWN_LIMITATIONS.md](docs/KNOWN_LIMITATIONS.md) lists what the code
does not do.

## The environment

* There is **no network**. Never run a command that needs one: no `curl`, no `git clone`, no package installs, no
  `dotnet add package`. The only sockets the tests and tools open are on loopback.
* The only SDK is **.NET 8** (`global.json` pins 8.0.100 and rolls forward within 8.0.x). Do not use C# newer than 12
  or APIs that .NET 8 lacks. `LangVersion` is 12 and `TreatWarningsAsErrors` is on.
* NuGet reads one source, the folder `offline/packages` (see `NuGet.config`). You cannot add a package. If a change
  seems to need one, find another way, and say so.
* No GPU, no Docker, no sound, no display. Interfaces for people, if you build any, are plain web pages opened in a
  browser, served from the local machine.
* Use an empty `NUGET_PACKAGES` folder inside the repository directory or `/tmp`, so an old package cache cannot hide a
  missing package.

## Rules for content and code

* **Everything is invented.** Names of units, buildings, technologies, spells and heroes, and every number, are your own.
  Do not reproduce or approximate the data of any existing game. A new rule or value gets a reason in a comment or in
  `docs/DECISIONS.md`, not a reference to another game.
* **No machine learning.** No neural networks, no training, no inference, no model files. A computer player is a set of
  rules in code (see `MedievalWarfare.AI`); in text call it a *computer player* or *bot*.
* **No secrets and no personal data.** No real e-mail addresses, keys, tokens, URLs of real services, or absolute paths
  of a person's machine, in code, tests, documents or commit messages.
* **Everything is in English**: code, comments, documents, test names, commit messages.
* No binary files (images, audio, fonts, archives, libraries). `tools/ci/check-no-original-files.sh` fails on them and on
  large files; run it before you commit.

## How to build and test

```sh
export NUGET_PACKAGES="$PWD/.nuget-cache"
dotnet restore MedievalWarfare.sln
dotnet build MedievalWarfare.sln -c Release
dotnet test MedievalWarfare.sln -c Release --no-build
```

* While you work, run one project or a filter: `dotnet test tests/MedievalWarfare.Sim.Tests -c Release --filter "FullyQualifiedName~Combat"`.
* The soak (`mw soak`) and the benchmark suite (`tests/MedievalWarfare.Benchmarks`) are never part of `dotnet test`. Run
  them only when the work needs them.
* Run `dotnet build` and the tests of the projects you touched before you stop. Do not leave the tree red.

## Determinism rules (the build enforces most of them)

* Simulation code (`Core`, `Content`, `Sim`, `Scripting`, `AI`, `Replay`) uses integers and `Fixed`. No `float`, `double`,
  `decimal`, `System.Random`, `Guid.NewGuid`, `DateTime.Now`, `Stopwatch`, string hash codes, or enumeration of
  `Dictionary`/`HashSet`. Analyzers MWD001-MWD005 fail the build on them; MWD006 forbids file and network I/O in `Sim`,
  `Scripting` and `AI`; MWC001 forbids culture-dependent string formatting.
* The only input of a match is its settings, map, ruleset and the commands of each tick. The computer player acts through
  commands only.
* A change that alters behaviour changes golden hashes (`tests/MedievalWarfare.Determinism.Tests`,
  `TriggerSnapshotTests`). Change a golden only on purpose, in the same commit as the behaviour change, with the reason in the
  commit message. A golden that moves while you did not mean to change behaviour is a bug; find it.
* A change to the snapshot or replay layout needs a new format version and a reader for the old one where the code
  promises one.

## Habits

* Work in small commits, each building and passing its tests.
* Keep documents truthful: when code and a document disagree, fix the document in the same commit.
* Prefer extending tests next to the code you change. `Sim.Tests` has helpers (`SimDriver`, `GameplayFixtures`).
* Do not add features nobody asked for, and do not rename or reorganise projects as a side effect.
