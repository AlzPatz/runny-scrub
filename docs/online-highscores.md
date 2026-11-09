# Online highscores

The game is offline-first: scores go to `LocalFileScoreBoard` (`src/RunnyScrub/Score/`), a JSON file in the data
folder (`$XDG_DATA_HOME/runny-scrub/scores.json`, falling back to `~/.local/share/runny-scrub/`). Everything that
talks to the score list goes through the async `IScoreBoard` interface (`SubmitAsync`, `TopAsync`,
`PersonalBestAsync`), so an online phase adds an `HttpScoreBoard` behind the same interface and changes nothing
else. This note is the plan for that phase. Nothing here is built yet.

## Hosting

The leaning is a Cloudflare Worker with a D1 (SQLite) database: one small script, one table, a free tier that
covers a hobby game, HTTPS and rate limiting at the edge, and no server to patch. Alternatives, in one paragraph: a
tiny ASP.NET Core service on a cheap VPS (same language as the game, so the stage 2 replay can run the game's own
code in-process, but a machine to maintain); a managed backend such as Supabase or Firebase (fast to start, but the
plausibility checks end up in someone else's rules language and the data in someone else's schema); or the
original's own PHP + MySQL host (already exists, but it is the code being replaced and it can't run the C# replay).
Stage 2 needs the same .NET build as the client, so whichever host is picked, the replay itself may run as a
separate job (a container or the VPS) that the Worker queues runs for.

## API

All bodies are JSON in the client's camelCase format (`ScoreJson.Options`).

- `POST /scores`: the body is one schema-1 `ScoreSubmission`:
  `{ schema: 1, gameVersion, installToken, name, score, distance, seconds, platforms, runSeed, startedAtUtc, steps,
  platformSnapshot, inputLog: { encoding: "rle-left-held", data } }`. The server recomputes `score` from distance,
  seconds and platforms with the same formula (`ScoreFormula`) and runs the stage 1 checks before it stores the row.
  Replies: 201 stored, 400 malformed or failed a check, 429 rate limited.
- `GET /scores/top?n=10`: the best n entries (n capped at 100), ordered by score descending, then the earlier
  `startedAtUtc`. Each entry is the display subset: name, score, distance, seconds, platforms, startedAtUtc.
- `GET /scores/best/{token}`: the best entry for one install token, or 404 if it has none.

The local board orders entries the same way, so the screens don't change when the board goes online.

## Token identity

Each install makes a random 128-bit token (`RandomNumberGenerator`, 32 lowercase hex chars) on first run and keeps it
in the file `token` in the data folder. The token is the player's identity: there are no logins, passwords or
accounts. Limits, stated plainly:

- A lost or deleted token is a new player. The old scores stay on the board under the old token, with no way back.
- Copying the file to another machine makes that machine the same player.
- Anyone who reads the token can submit as that player. It is an identity, not a secret worth protecting harder.
- Names are not unique; two players may both be "ALEX". The token, not the name, says whose personal best it is.

The display name set with "Set Name"/"Change Name" is kept in the file `name` next to `token`; with no name set,
submissions carry the default "RUNNER".

## Anti-cheat

The client is open and runs on the player's machine, so the server can never fully trust a score. The aim is to make
cheating more work than it is worth, in two stages.

### Stage 1: plausibility

Cheap checks on every `POST /scores`, before storing:

- The score matches `ScoreFormula` for the submitted distance, seconds and platforms.
- Time against steps: `seconds` must equal `steps × 1/60` (the fixed step; the client computes it as steps × the
  float step widened to double), within a small tolerance.
- Distance against time: `distance ≤ 475 px/s · t + slack`. 475 px/s is the runner's top speed, and the P0 sim found
  `d = 475·t − 86 px` on every run (sd 2 px), so a small slack (for example 64 px) is plenty.
- Platforms against time: `platforms ≤ 0.8 per second · t` (+1 for very short runs). The sim measured about 0.6 per
  second of survival.
- The input log decodes and its step count equals `steps`.
- `gameVersion` is a known released version.
- Rate limits per token and per address: for example at most one submission per 10 s per token and a daily cap per
  address, since no real run is shorter than a few seconds.

### Stage 2: headless replay

The run is deterministic: a fixed 1/60 step, one seeded mulberry32 stream, and the platform builder on its own stream
seeded with `runSeed` at game_init (A3). So `runSeed` + `platformSnapshot` + `inputLog` is enough to replay a run.
The server runs the same game build headless (no window, no audio), restores the snapshot, seeds the platform
stream, feeds the logged left-held bit to each step and checks that the run dies on the submitted step with the
submitted distance and platforms. The replay must use the same build and runtime as the client that made the run
(floating point and `Math.Sin`/`Math.Cos` results are only trusted on the same build); `gameVersion` selects it.

The recorder seam is `GameLoop.Frame`, right after `var state = input.Consume(Tick + 1);`: while the run is in the
`game` state, the step's `LeftHeld` bit is appended to the log, and a replay swaps `Consume` for the log, the same
seam the scripted-input tool uses. Ticket T16 proves the replay locally (a recorded run replays to the same death
step and score) before any server work starts. Runs that fail replay are kept but hidden, for the operator to look at.

## Server-issued seed

The original asked `startsession.php` for a session key before a run could start. The online upgrade of that
handshake is a server-issued seed: at run start the client asks the server for a `runSeed` (and gets a signed,
single-use run id with it), and the submission must carry that seed and id. A player can then no longer pick a
favourable seed or replay one good level for ever, and the server knows when each run started. Offline, the client
keeps drawing `runSeed` from its own stream, and those scores stay local.

## Privacy

The server stores only what the submission holds: the chosen display name, the install token, the run's numbers and
its replay data. No account, e-mail, password or device data. The client address is used for rate limiting only and
is not stored with the score. The display name is shown publicly; the token is never shown on a public list.

## What the operator tests by hand

- Play a run to the end and check the score appears on View Champions and the end screen, ordered as expected.
- Quit and restart the game: the same list and personal best come back, and the `token` file is unchanged.
- Delete `scores.json` while the game is closed: the game starts with an empty list and writes a new file.
- Write junk into `scores.json`: the game sets it aside as `scores.json.bad` and starts a fresh list.
- With the online board: submit from two machines, check `GET /scores/top` and `GET /scores/best/{token}` in a
  browser, edit a submission's distance by hand and check stage 1 rejects it, and submit too fast to see the rate
  limit.
- Replay a submitted run with the headless build and check it dies on the same step with the same score.
