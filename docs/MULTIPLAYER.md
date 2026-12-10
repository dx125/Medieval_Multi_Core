# Multiplayer

How a match runs over the network today (all of it exists in code), and what the online service around it is meant
to become (the [roadmap](ROADMAP.md)).

## The idea

Every peer runs the whole simulation. Only commands travel: "unit 12 moves to (40, 7)". A relay decides in which tick
each command lands and sends the closed tick to everybody. Because the simulation is deterministic, all peers compute
the same state; to prove it they exchange state hashes, and a mismatch (a desync) is found within ten ticks.

```
 client A ----\                                   /---- client C
 client B -----+--UDP--  relay (RelayServer)  --+----- client D
 bot slots: simulated inside every client by the AI, not by the relay
```

The relay never simulates and needs no game content. It forwards opaque command payloads, so a community server is cheap.

## Life of a match

1. **Lobby.** A client sends `Hello(Create)`; the relay answers `Welcome` with a lobby code, the client's slot and a
   session token. Others `Hello(Join)` with the code. The relay broadcasts `LobbyState` after every change. The host
   sets the settings (`SetSettings`, opaque to the relay), opens, closes and fills slots with computer players
   (`SetSlot`); members choose colour, team and culture (`SetChoice`) and set ready (`SetReady`; settings are locked
   while ready).
2. **Load.** The host sends `StartRequest` when every human is ready; the relay sends `Load`. Each client builds the
   match from the settings and answers `Loaded` with its **match fingerprint** (ruleset, map, computer-player plans,
   settings) and the initial state hash. If a fingerprint differs, the match is refused and the kingdom that differs is
   named. When all agree the relay sends `Start`.
3. **Play.** Each tick every client sends `Batches` (its commands for a future tick, empty as a heartbeat, plus
   acknowledgements and state hashes). The relay closes each tick at a deadline, stamps and orders the batches it has
   and sends `Closures` to all. A batch that missed its tick is moved to the next open one and its owner is told
   (`Late`). Each client chooses its own input delay from the smoothed round-trip time and its variance
   (`InputDelayController`); a late batch raises it at once and it falls slowly.
4. **Integrity.** Every 10 ticks clients report their state hash; the relay compares them. On a mismatch it sends
   `Desync`, asks for snapshots (`SnapshotRequest`, `Snapshot`) and writes a desync bundle that
   `mw desync diff` compares component by component.
5. **Drops and rejoin.** A member that drops can `Hello(Rejoin)` with its token; the relay has another peer send a
   snapshot and serves it with every closed tick after it (`Resume`). After a timeout (30 s) the drop policy decides
   the kingdom's fate: a computer takes over, it becomes neutral, or it is defeated. Other members can vote to wait
   (`WaitVote`).
6. **Pause and saves.** `Pause` and `PauseState`; a multiplayer save is proposed by the host and needs the consent of
   every connected human (`SaveRequest`, `SaveProposal`, `SaveVote`, `SaveOutcome`).
7. **End.** The relay sends `End`; clients write a replay (`.mwrep`) that `mw replay verify` re-simulates.

## Robustness

All network input is treated as hostile. Counts and sizes in the protocol are bounded, parsing never trusts a length,
every message type is rate-limited, and a peer that breaks the rules is disconnected. Fuzz targets for the parser are in
`Net/Protocol/FuzzTargets.cs`. Connection attempts and lobbies per address are limited.

## The service process

`MedievalWarfare.Server` hosts the relay: UDP on 47625, HTTP on 8080 with `/lobbies`, `/healthz` and `/metrics`, JSON-line
logs, at most 256 lobbies and 1,024 peers by default (options and environment variables in `ServerOptions`). Desync
reports are kept in a directory, the newest 200.

## Where the engine stops and the service begins

| Today | Missing for an online service |
|---|---|
| a relay that forgets a lobby when it ends | a record of every match: players, settings, commands, result |
| per-match replays written by clients | replays written and checked by the server; an audit that finds a tampered or non-reproducible match |
| a session token per slot | a player identity that outlives one lobby; a history; a rating |
| a lobby browser and a host who fills slots | matchmaking that groups players of similar rating and fills with computer players |
| one single-threaded relay | many lobbies spread over cores, with a load test that proves the deadline holds |
| rejoin for a dropped player | spectators and late observers from snapshots |
| a lobby admits only the host's engine version | content that a client lacks is fetched, verified by hash, and cached |
| a read-only status API | an operator console and API: lobbies, matches, replays, health |

Each row is a stage of the roadmap.

## Limits that shape the design

* UDP only (LiteNetLib); the protocol is not encrypted and identity is a session token per slot. These are facts, not
  plans: encryption and accounts with credentials are out of scope here.
* At most 8 players; the tick is 50 ms of game time.
* The relay is single-threaded.
* A lobby admits only clients of the host's engine version and content.
