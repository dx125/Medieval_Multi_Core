# History

## Origin

Medieval Multi Core starts from **MedievalWarfare**, a deterministic RTS engine in C# for .NET 8 (about 119,000 lines of C# in
eleven source projects and fourteen test projects). Its eleven commits are part of this repository's history (`git log` shows
them before the first commit of this repository's own work).

The code, the numbers and all content are original and invented; see `docs/KNOWN_LIMITATIONS.md`.

## What was kept

Everything the multiplayer path needs, which is nearly all of the engine: `Core`, `Analyzers`, `Content`, `Sim`, `AI`,
`Net`, `Replay`, `Server`, `Game`, `Tools.Cli` and their tests. Namespaces keep the `MedievalWarfare.*` names; renaming
them would touch every file and add nothing.

## What was removed

See [SCOPE.md](SCOPE.md#removed).

## What changed in the documents

The README, the roadmap, the scope note, the multiplayer note and the verification list are new. `ARCHITECTURE.md`,
`DECISIONS.md` and `KNOWN_LIMITATIONS.md` describe the engine and are kept, with the removed parts taken out.
