# MedievalWarfare.Server: relay and lobby service

The headless relay/lobby service. It hosts `MedievalWarfare.Net.Relay.RelayServer`, the same code a LAN host embeds: lobbies by code, chat, the loading barrier, the lockstep tick authority, desync
reports, rejoin, drop policy, saves and pauses. It never simulates and needs no game content.

## Run

```sh
dotnet run -c Release --project src/MedievalWarfare.Server -- --udp-port 47625 --http-port 8080
```

| Option | Environment | Default | |
|---|---|---|---|
| `--udp-port` | `MW_UDP_PORT` | 47625 | relay port players connect to |
| `--http-port` | `MW_HTTP_PORT` | 8080 | HTTP API, 0 = off |
| `--http-host` | `MW_HTTP_HOST` | `+` | `localhost` keeps the API on loopback |
| `--desync-dir` | `MW_DESYNC_DIR` | `./desync` | `.mwdesync` reports |
| `--max-desync` | | 200 | reports kept |
| `--max-lobbies` | `MW_MAX_LOBBIES` | 256 | |
| `--max-peers` | `MW_MAX_PEERS` | 1024 | |

## HTTP API (read-only)

* `GET /lobbies`: public lobbies as JSON (`code`, `name`, `players`, `maxPlayers`, `phase`, `version`).
* `GET /healthz`: `ok`.
* `GET /metrics`: Prometheus text format (`mw_lobbies`, `mw_matches`, `mw_peers`, `mw_desyncs_total`,
  `mw_rejoins_total`, `mw_takeovers_total`, `mw_rate_limited_total`, `mw_late_batches_total`, ...).

Lobbies are created and joined over UDP only. The game's browser uses the same UDP port (one unconnected datagram).

## Logs

One JSON object per line on stdout: `{"ts":"...","event":"match.start","lobby":"ABC234","slot":1,"detail":"..."}`.
Events: `relay.start`, `lobby.create`, `member.join`, `member.rejoin`, `member.drop`, `member.kick`, `hello.refused`,
`match.load`, `match.barrier`, `match.start`, `match.desync`, `desync.report`, `match.resume`, `match.takeover`,
`match.pause`, `match.save`, `lobby.end`, `service.ready`, `service.stop`. Player names appear only in `member.join`.
IP addresses appear only in `hello.refused`.

## Operating notes

* A termination signal ends every match with `Shutdown` and exits within a second.
* Only UDP 47625 must be reachable from players. Keep the HTTP port private or behind a proxy if you do not want to
  publish the lobby list and metrics.
