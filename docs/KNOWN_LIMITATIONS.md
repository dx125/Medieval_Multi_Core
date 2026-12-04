# Known limitations

Facts about the code as it is. This file lists no goals and no plans.

## Content

* All game content is synthetic. `SyntheticContent` builds the tables the tests and tools use: one culture (`west`) with a
  full set of units and buildings, a second (`south`) with two units and one building, and common objects (walls,
  gates, towers, ships, animals, neutral creatures, items, resource nodes). The ruleset lists a third culture (`east`),
  which has no tables of its own.
* There are two rulesets: `base` and `variant`; `variant` patches `base` and sets no value that differs from it.
* Technologies, upgrades and spells are present as keys with invented costs and times; only some have effects in
  `base.yaml`.
* Hero names are three and two invented names per culture.
* The data tables are JSON documents shaped like INI sections and TSV tables; there is no importer for any external
  format in the repository.
* A content package is a ZIP archive without ZIP64 support.
* The map generator makes five map types (archipelagos, island, continental, lakes, dry) or picks one at random, on four
  terrain sets (grass, summer, desert, winter), in four sizes (tiny to large).

## Simulation

* At most 8 players (`ruleset.maxPlayers`). The tick is 50 ms of game time.
* Snapshots are little-endian only. Format version 28; saves from format 21 on are readable, replays and rejoins need
  the exact format.
* Land units move from tile to tile, one to a tile (`gameplay.movement: cells`); ships and siege units use other
  locomotors. Building placement is on a tile grid.
* The simulation runs on one thread per match, with a fork/join worker pool inside systems.
* A tick that throws leaves the simulation faulted; it does not recover.

## Computer player

* One plan ships (`DefaultPlan`), played at three difficulties (easy, normal, hard). It names classes of `base.yaml`
  only.
* The rule engine has no arithmetic: conditions compare counts, flags, difficulty, culture, time and chance.
* The executors assume the class structure of `base.yaml` (a seat building, peasants, barracks-like producers).

## Scenario engine

* The expression language is integer-only. Division and remainder by zero give 0.
* Players in scenario data are numbered 1 to 8; a player mask has bit 0 for player 1.
* An unrecognised event never fires; an unrecognised action records a scenario fault.

## Networking

* UDP only, through LiteNetLib. The protocol is not encrypted. Identity is a session token per slot.
* The relay is single-threaded.
* The server's HTTP API is read-only and unauthenticated; it answers cross-origin requests.
* A lobby admits only clients of the host's engine version.

## Tools and tests

* `mw soak` and the benchmark suite are not part of `dotnet test`.
* `Determinism.Tests` pin hashes of fixed scenarios; they change with any change of behaviour or of the synthetic
  content.
* There is no continuous-integration configuration in the repository.
