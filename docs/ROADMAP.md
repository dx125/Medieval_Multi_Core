# Roadmap

## Goal

Turn a working relay and lobby into an online service: matches that are recorded and audited, players with a
history and a rating, matchmaking that fills with computer players, a relay that scales across cores, spectators,
content that is fetched on demand, and an operator console.

The engine under it is finished and stays deterministic. Every stage below adds server-side code around it and
leaves the golden hashes of `tests/MedievalWarfare.Determinism.Tests` unchanged. If a stage has to change one, that
is a decision with its reason, committed with the change (see `docs/DECISIONS.md`).

## How the stages are planned

Each stage is a milestone of its own, 3-6 hours, ending in a working and tested state with an acceptance bar that can
be measured on one machine over loopback (`mw soak`, `tests/`, the benchmark suite). Stages are sequential; each builds
on the previous one. Dependencies on packages are kept to the permissive list of `scripts/check-licenses.sh`
(MIT, Apache-2.0, BSD, ISC); any package added to a project must appear in the output of `scripts/pack-offline.*`.

Common rules for every stage:

* New logic goes into engine-free classes with unit tests; hosts (the server process, the CLI) only wire it up.
* A differential or property test where a simple reference exists (brute force, a published example).
* The architecture tests are extended when a stage adds a project or a dependency rule.
* The numbers of a bar are measured with a fixed seed and written under the stage when it is done.

## Stage 1: detach the single-player layer (4-6 h)

[SCOPE.md](SCOPE.md) lists what is still tied to the network path. Split `Game/Campaigns/CampaignPlay.cs`: the
custom-map types (`MissionContent`, `CustomMapEntry`, `CustomMapSettings`, `CustomKingdom`, `ScenarioMatch`) move to
`Game/Maps`; the campaign flow types and `PlayerProfile` / `CampaignProgress` go. `SaveGame` keeps only the custom-map
kind. Put the trigger engine behind an interface (`IScenarioHost`) that `GameSession`, `MatchSetup` and
`MatchFingerprint` use, so that `Game` no longer references `Scripting`; the Scripting project plugs in from the
hosts (server, CLI) that want scripted custom maps.

Acceptance bar:

* `MedievalWarfare.Game` has no project reference to `MedievalWarfare.Scripting`; an architecture test enforces it.
* All Determinism goldens are unchanged. Match fingerprints of skirmishes and of scripted custom maps are the same
  bytes as before the change (a test pins both).
* A scripted custom map still plays through a relay in `mw soak` and produces a verifying replay.
* No type named `Campaign*` remains outside the Content scenario codec, or that is documented as kept in SCOPE.md.

## Stage 2: record every match on the server, and audit it (5-6 h)

The relay sees every closed tick. Let it write a server-side replay of each match (settings, map and ruleset hashes,
ordered command sets, reported state hashes) in the existing `.mwrep` format, and add an **audit worker** that
re-simulates a finished replay with `ReplayVerifier` on a background thread pool and stores a verdict: verified, or
the first tick whose hash differs, with the slot that reported it.

Acceptance bar:

* A 20-minute match of 4 players plus 2 computer players is recorded with at most 1% extra relay CPU and verified
  in at most one fifth of its real duration on four cores.
* Tampering test: flipping one command byte, or one reported hash, in a recorded match makes the audit report the
  exact first diverging tick; an untouched match verifies.
* The recorded replay is byte-identical to the one a client of that match writes (modulo the player-name block).
* Recording is bounded: a stalled disk drops the recording and says so in `/metrics`, never delays a tick.

## Stage 3: players and match history (4-5 h)

A player identity that outlives a lobby: a stored player (id, display name, created at) and a stored match (id, time,
settings summary, players with slot and result, replay path, audit verdict). SQLite through `Microsoft.Data.Sqlite`
behind `IMatchStore` and `IPlayerStore`, with numbered migrations. The relay reports matches through the interface; a
null store keeps today's behaviour. The HTTP API gains read-only `/players/{id}` and `/matches?player=`.

Acceptance bar:

* Migrations run from an empty database and from every earlier version (test per version step).
* 10,000 stored matches: listing a player's last 50 matches takes at most 20 ms; a match insert at most 5 ms.
* A crash between writing the replay and the database row leaves no row pointing to a missing file, and a recovery
  pass removes orphan files (fault-injection test).
* The store interface has an in-memory implementation that the relay tests use.

## Stage 4: rating and matchmaking with bot filling (5-6 h)

Rating by the Glicko-2 system as a pure, deterministic class, applied when a match is stored. A matchmaking queue:
players ask for a mode (2 to 8 slots); the queue groups them by rating window that widens with waiting time, creates
the lobby on the relay, and after a timeout fills the empty slots with computer players of a matching difficulty.

Acceptance bar:

* The rating class reproduces the worked example of the Glicko-2 paper (rating 1500, deviation 200, volatility 0.06
  against three opponents gives about 1464.06, 151.52 and 0.05999) to the published precision, and passes property
  tests (a win never lowers the rating; a longer break never lowers the deviation).
* A simulated arrival of 10,000 players with a seeded random process: no player waits longer than the fill timeout
  plus 1 s; the median rating spread inside a lobby is at most 150 for modes with 4 or more slots; the same seed
  gives the same assignments.
* A matched lobby reaches the loading barrier through the real relay in `mw soak`.

## Stage 5: relay sharding and a load test (5-6 h)

The relay is single-threaded. Run lobbies on several loops, each owning its lobbies and its sockets' work, with a
dispatcher that places a new lobby on the least loaded loop and never moves it. Extend `mw soak` into a load driver:
many lobbies of 2 to 4 humans plus bots, with the existing impairment proxy.

Acceptance bar (on four cores, loopback):

* 300 concurrent lobbies of 4 clients: the share of ticks closed later than 5 ms after their deadline is under 0.1%
  and the p99 lateness is under 10 ms.
* Memory per idle lobby at most 100 KB; per running lobby at most 2 MB (measured, not estimated).
* With one loop stalled by a test hook for 2 s, lobbies on the other loops are not delayed beyond the same bar.
* The single-loop configuration remains available and passes the existing relay tests unchanged.

## Stage 6: spectators and late observers (4-5 h)

A spectator role: joins a running match without a slot, receives the same closed ticks, and starts from a snapshot taken
from a player. Observation is delayed by a configurable number of ticks. Spectators never send commands, never count
towards the player limit, and are limited per lobby.

Acceptance bar:

* A spectator that joins at tick N computes, from then on, exactly the state hashes the players report (test with
  joins at several ticks, including during a pause).
* 50 spectators in one lobby increase the lateness of tick closing by at most 5% against none.
* A spectator that sends a command, or floods, is disconnected and the match is not affected.
* The delay is enforced: a spectator never receives tick T before tick T plus the delay has been closed.

## Stage 7: content distribution (4-5 h)

A lobby today admits only clients of the host's engine version and content. Let the server publish a manifest of the
content packages a lobby needs (names and hashes), serve the packages over HTTP by hash with range requests, and let a
client download what it lacks, verify the hash, and keep a cache.

Acceptance bar:

* A client with an empty cache joins a lobby that uses two packages, and reaches the loading barrier.
* A package that is corrupted in transit, or whose hash differs from the manifest, is rejected and never cached;
  an interrupted download resumes from the bytes already verified.
* The cache is bounded and evicts the least recently used package that no lobby needs.
* A package served twice to 20 clients is read from disk once (the server keeps it in memory while in use).

## Stage 8: operator console and API (3-4 h)

A small page served by the server process (no build tooling): live lobbies, running matches with tick and latency, finished
matches with their audit verdicts, desync bundles, health. The same data as JSON endpoints, plus counters in
`/metrics`.

Acceptance bar:

* The page updates from a stream or a poll at most once a second and holds 300 lobbies without lag (checked by hand).
* Every number on the page equals the value in the matching JSON endpoint and in `/metrics` (a test compares them).
* All endpoints are read-only; a test sends every write method to every route and expects a refusal.

## Order and total

Stages 1 to 8, about 34-43 hours. Stage 1 first, because it decides how much of the engine the later stages carry.
Stages 5 and 6 can swap places.
