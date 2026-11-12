# Tuning

The game has two built-in tuning profiles (`src/RunnyScrub/Engine/Tuning.cs`):

- **Original**: the original game exactly, bit for bit. Every test, frame capture, check run and replay uses it.
- **Default**: the operator's game. A normal run uses it, overlaid by `runny-tuning.json` when that file exists.

## Knobs

| Knob (json name) | Range in the json | Default | Original | What it touches |
|---|---|---|---|---|
| `grayscaleAmount` | 0..1 | 0.0 | 1.0 | Look only. How much the GRAYSCALE screen effect replaces the colour with its luma while the effect is on (`Effects.GrayscaleAmount` → `RenderState` → the `Grayscale` field of the `pp.glsl` uniform block and its CPU twin `PpMath`). 1 is the original full grey; 0 leaves the colour unchanged. The toggle and its fade-in are unchanged. |
| `lightningMeanSeconds` | 0.5..600, or `null` | 6.4 | `null` | Look (but see Determinism). The mean idle gap in seconds from the end of one bolt to the start of the next. Each idle step starts a bolt with the chance 1 − exp(−step/mean), so the gaps are memoryless: quick successions happen. A bolt lasts 0.375–0.75 s and only one runs at a time, so with 6.4 bolts start about every 7 s. `null` is the original per-step roll (`StormIntensity * LightningProb`, 2 % per step) on the same code path. |
| `longJumpGravFactor` | 0.15..1.0 | 0.3 | 0.3 (`MainWorld.CharacterLongJumpGravFactor`) | Gameplay. The gravity scale while the jump is held on the way up. The runner (`Character`) and the platform builder's jump-peak estimate (`PlatformBuilder`) both read this one knob, so the level is built for the jump the runner makes. |
| `rampSeconds` | 0, or 30..3600 | 480 | 0 (no ramp) | Gameplay. Run time in seconds (game steps × 1/60, the 5 s intro excluded) at which difficulty and speed reach their max. 0 turns the ramp off: the run keeps the start values and the game logic writes nothing. |
| `difficultyStart` | 0..0.8 | 0.3 | 0.3 | Gameplay. Difficulty at ramp time 0 (gap stretch, trend changes, skip and short-gap chances). |
| `difficultyMax` | 0..0.8, and ≥ `difficultyStart` | 0.8 | 0.3 | Gameplay. Difficulty at and after `rampSeconds`. |
| `speedStart` | 300..700 | 475 | 475 (`MainWorld.CharacterSpeedBase`) | Gameplay. Run speed target in px/s at ramp time 0. |
| `speedMax` | 300..700, and ≥ `speedStart` | 600 | 475 | Gameplay. Run speed target in px/s at and after `rampSeconds`. |
| `upJumpCapFraction` | 0.5..1.0 | 0.9 | 1.0 | Gameplay. K2: an up-step pushed past the long jump's peak whose rise is above 90 % of the jump height at that distance is lowered to this fraction of that height. 1.0 is the original (the height itself); 0.9 matches the original's own comment. |
| `rampExponent` | 0.25..2 | 0.5 | 0.5 (unused: no ramp) | Gameplay. The ramp's shape: u = clamp(t / `rampSeconds`, 0, 1)^exponent; difficulty = start + u·(max − start), speed likewise. 0.5 (the square root) rises fast early: a 30 s run is at 0.425 / 506 px/s, 2 min at 0.55 / 537.5, 8 min at 0.8 / 600. 1 is linear. |

### The ramp

With a ramp the game logic sets the difficulty and the speed target from the curve on every game step, before the
runner and the platform builder update, and puts the start values back at game_init and when the run ends. The
platform builder plans each new platform for the speed and difficulty the runner will have when it reaches the
platform's take-off edge (about 3400 px ahead), not the current ones, so every jump is built for the speed it is
taken at. The test suite checks the json corners (`speedMax` 700 with `difficultyMax` 0.8, and 600 with 0.8) for
reachable platforms; if a corner ever fails that check, its range here is narrowed rather than the check loosened.
The difficulty range was narrowed that way from 0..1 to 0..0.8: at 1.0 the builder's gap stretch (0.1·10^d) puts
flat gaps beyond the runner's real reach (2648 of 3 × 5000 platforms unreachable at 700 px/s).

The check flags one kind of platform in the original game as well: the final of a skip pair whose island it also
judges unreachable (a skip pair after a narrow platform, the final about 160 px higher). The original game has 5
of these in 3 × 5000 platforms; nobody has met one in play, so they are taken as a known checker miss on skip islands
and the builder's skip case is left as the original has it. The tests pin Original's five exactly. A ramped run
fails on any other unreachable platform, and on these only when they are more than 3 times as common per skip
pair as in the original (a higher difficulty builds more skip pairs: 3 % at 0.3, 8 % at 0.8).

## runny-tuning.json

- **Where:** `runny-tuning.json` next to the executable (`AppContext.BaseDirectory`). The game never writes it. A
  missing file is silent.
- **Shape:** one flat object, camelCase names, every field optional, overlaid field by field on Default:

  ```json
  { "grayscaleAmount": 0.0, "lightningMeanSeconds": 6.4, "longJumpGravFactor": 0.3,
    "rampSeconds": 480, "difficultyStart": 0.3, "difficultyMax": 0.8, "speedStart": 475, "speedMax": 600,
    "upJumpCapFraction": 0.9, "rampExponent": 0.5 }
  ```

  `"lightningMeanSeconds": null` selects the original per-step roll; `"rampSeconds": 0` turns the ramp off.
- **Rejections**, one stderr line each:
  - malformed json, or a root that is not an object: the whole file is ignored (Default);
  - an unknown field: ignored, the line names it;
  - a value of the wrong type or outside its range: that field keeps the Default value, the line names the field, the
    value and the range.
  - a max below its start after the overlay (`difficultyMax` < `difficultyStart`, or `speedMax` < `speedStart`): both
    fields of that pair keep the Default values, the line names both.
  - a file that exists but cannot be read: Default.

## Which profile a run uses

In this order (`RunnyApp.ChooseTuning`):

1. **Check run → Original.** Any of `RUNNY_SHOT_DIR`, `RUNNY_SHOT_TICKS`, `RUNNY_SHOT_EXIT`, `RUNNY_INPUT_SCRIPT` or
   `RUNNY_AUTOCLICK_TICKS` set to a non-empty value. The file is not read.
2. **`RUNNY_TUNING=original` → Original.** For side-by-side comparison; the file is not read. Any other value is
   ignored.
3. **Otherwise** Default, overlaid by `runny-tuning.json`.

## Determinism

| Kind | Knobs | What a change does | Replays and submissions |
|---|---|---|---|
| Look | `grayscaleAmount` | Touches no random stream. | Unaffected. |
| Lightning | `lightningMeanSeconds` | Changes nothing in a run's own platform stream. Bolts draw from the global stream, so it changes how many global draws happen before game_init, and so which run seed game_init draws. | Unaffected: a submission carries its run seed. |
| Gameplay | `longJumpGravFactor`, `rampSeconds`, `difficultyStart`, `difficultyMax`, `speedStart`, `speedMax`, `upJumpCapFraction`, `rampExponent` | Changes what a seed and an input log produce. | A submission records the gameplay knobs in an optional `gameplayTuning` object when they differ from Original; the replay builds its world with them (Original when the key is absent). |

## Submissions

`gameplayTuning` is the last key of a submission and is left out entirely when the gameplay knobs equal Original, so
an Original run's submission is byte-identical to before. When any gameplay knob differs it carries all eight, for
example:

```json
"gameplayTuning": { "longJumpGravFactor": 0.3, "rampSeconds": 480, "difficultyStart": 0.3, "difficultyMax": 0.8,
                    "speedStart": 475, "speedMax": 600, "upJumpCapFraction": 0.9, "rampExponent": 0.5 }
```

so every Default run carries it (Default has a ramp). A submission made before the ramp knobs existed carries only
`longJumpGravFactor`; a missing ramp knob replays as Original's (no ramp, K2 at 1.0), exactly as that run was played.
The submission `schema` stays **1**: the key is optional and absent for every Original run, and the json tests pin the
schema-1 key list for those runs unchanged. Tuned runs go on the same local board, with no filter.
