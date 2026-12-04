# Key decisions

Short statements of the decisions the code is built on, with the reason for each. They are the constraints a change
has to respect or consciously revisit.

1. **The simulation is deterministic and its only input is commands.** A match is its settings, map, ruleset and the
   ordered command sets of its ticks. This makes lockstep networking, replays, saves, desync diagnosis and balance runs
   possible with one mechanism.
2. **Fixed-point and integers, no floating point in simulation code.** Floating point differs between compilers, JIT modes
   and platforms. The analyzers (MWD001 and friends) turn violations into build errors instead of review comments.
3. **State is hashed, not trusted.** Every tick has a state hash, every 20th a full-state hash. Peers compare hashes,
   snapshots carry theirs and re-check it on restore, replays store them. A desync is found within ticks and can be
   located component by component.
4. **Rules are data.** Unit, building and technology numbers, culture lists, constants and effects live in YAML rules and
   JSON tables and compile into an immutable `Ruleset`. Code names no culture and no unit except in test, demo and
   benchmark scenarios; `CivilizationKeyTests` ratchets the exceptions so the list only shrinks.
5. **The compiled ruleset and map are the contract between content and simulation.** `Sim`, `Scripting` and `AI` may use
   only the compiled types of `Content`, never its VFS, packages or compiler. This keeps content tooling free to change.
6. **Count budgets instead of time budgets.** Pathfinding spends node expansions per tick, the computer player spends
   instructions per tick, and a request is always completed at a minimum rate. A slow machine runs the same match
   slower, never differently.
7. **Parallel work is partitioned by data.** `DeterministicWorkerPool` takes job boundaries from the data and merges
   outputs in job order, so any worker count gives the same result, including one.
8. **Components are dense arrays in sparse sets.** Hot stores are copied as blocks into snapshots; cold stores are
   serialized per value. A snapshot is versioned, little-endian only, and carries the full-state hash of what it holds.
9. **Lockstep through a relay.** A central relay closes ticks at a deadline and forwards command sets; it never
   simulates and needs no game content, so a community server is cheap to run. Peers choose their own input delay from
   measured round-trip time.
10. **All network input is hostile.** Every count and size in the protocol is bounded, parsing never trusts a length,
    every message type is rate-limited, and a peer that breaks the rules is disconnected. Fuzz tests exercise the parser.
11. **The computer player acts only through commands.** It reads the world through read-only views (an architecture test
    checks the compiled IL) and its plan is plain data (`AiProgram`), so its state is part of snapshots and its hash is part
    of the match fingerprint.
12. **Peers must agree on content before a match starts.** A match fingerprint (ruleset, map, computer-player plans,
    settings) is exchanged at load; a mismatch is refused with the name of the kingdom that differs.
13. **Integer overflow is a policy.** Debug builds throw, Release builds saturate and log; the mode is written into
    replays. A replay made under one mode is not verified under the other.
14. **The session layer is headless.** `Game` produces frames, notices and state; drawing, input and audio belong to a
    host that is not part of this repository.
15. **Dependencies are few and permissive.** The runtime uses `System.IO.Hashing` and `LiteNetLib`; every package in
    the offline feed must be MIT, Apache-2.0, BSD or ISC.
16. **No network at build, test or run time** except the loopback sockets of the multiplayer tests and the soak.
