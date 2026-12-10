# Scope

This repository is the multiplayer core: what is needed to run online matches and to build services around them.
It was cut from a larger single-player engine. The cut was done with a code search and no compiler at hand, so it
removed only what could be shown, by search, to have no remaining users. The rest is documented here as the first
piece of work of the [roadmap](ROADMAP.md).

## In scope

| Project | Why |
|---|---|
| `Core`, `Analyzers` | Determinism is the foundation of lockstep play. |
| `Sim`, `Content` | Every peer runs the whole simulation. |
| `Net`, `Server` | Relay, lobby, wire protocol, desync detection, the service process. |
| `Replay` | Recorded matches and their verification. |
| `Game` (session, multiplayer, maps, diagnostics) | Match setup, fingerprints, lockstep driver, LAN host, replay playback. |
| `AI` | Computer players fill empty slots and take over dropped players. |
| `Tools.Cli` | `bench`, `mapgen`, `replay`, `desync`, `soak`. |

## Removed

* The headless campaign solver (`CampaignAutoplay`) and the demo campaign (`DemoCampaign`).
* The save library (`SaveLibrary`).
* The `mw campaign` command and the tests that only existed for the removed code (`CampaignTests`,
  `SolverGoalTests`, `CampaignCommandTests`, and the solver-assistance test of `ScenarioMatchTests`).

## Still present, and why

Scripted custom maps are part of the network path. A custom map carries a scenario (triggers, rules, conversations);
a match on it needs the scenario in every peer, its hash in the match fingerprint, and the trigger state in the
snapshots. The campaign layer lives in the same files as the types this needs.

| What | Where | Tied to the network path through |
|---|---|---|
| `MedievalWarfare.Scripting` (14 files, about 3,600 lines) | project | `Game/Session/GameSession.cs` attaches a `TriggerSystem` to the simulation; `Game/Session/MatchSetup.cs` holds `TriggerOptions` and `IMatchPreparation.Prepare(Simulation, TriggerSystem?)`; `Game/Session/MatchFingerprint.cs` hashes the scenario and the trigger options |
| `ScenarioPresenter` and its view types | `Game/Scenario/` | `GameSession.Scenario`, `GameFrame.Scenario`, scenario notices and replies |
| `MissionContent`, `CustomMapEntry`, `CustomMapSettings`, `CustomKingdom`, `ScenarioMatch` | `Game/Campaigns/CampaignPlay.cs` | `MatchDescriptor.ToSetup`, `ReplayPlayback`, `NetworkMatch` and `NetworkTypes` take custom maps from here |
| `CampaignFlow`, `CampaignCarry`, `MissionEnd`, `ICampaignSource`, `InMemoryCampaignSource` | `Game/Campaigns/CampaignPlay.cs` | none on the network path; they share the file with the types above |
| `MapAssets` | `Game/Campaigns/MapAssets.cs` | `MatchSetup.MapAssets` |
| `SaveGame`, `SaveKind` | `Game/Campaigns/SaveGame.cs` | the custom-map kind is tested in `CustomMapSetupTests`; the campaign kind needs `CampaignProgress` and `ICampaignSource` |
| `PlayerProfile`, `CampaignProgress`, `ProfileStore` | `Game/Campaigns/PlayerProfile.cs` | `SaveGame` uses `CampaignProgress` |
| Scenario hooks in the simulation | `SimEventKind.ScenarioFault/ScenarioMessage/ConversationOffered/MapRequested`, `CommandKind.ScenarioReply` | part of the command and event vocabulary; replays and snapshots contain them |
| Content: `Compiled/Scenario/CampaignData.cs`, `CampaignJson.cs` | `MedievalWarfare.Content` | the scenario codec lives next to the campaign graph |

Roadmap stage 1 turns this table into work: split `CampaignPlay.cs`, move the custom-map types out, put the trigger
engine behind an interface so a build without it still plays skirmishes, then delete what is left of the campaign layer.
The determinism goldens must not change for skirmishes, and the architecture tests are extended to enforce the new
dependency rule.

## Out of scope

Rendering, input, audio and any client. `Game` produces frames for a client to draw; the client is a separate program.
Account passwords, encryption and other security features are not part of the plan.
