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

## runny-tuning.json

- **Where:** `runny-tuning.json` next to the executable (`AppContext.BaseDirectory`). The game never writes it. A
  missing file is silent.
- **Shape:** one flat object, camelCase names, every field optional, overlaid field by field on Default:

  ```json
  { "grayscaleAmount": 0.0, "lightningMeanSeconds": 6.4, "longJumpGravFactor": 0.3 }
  ```

  `"lightningMeanSeconds": null` selects the original per-step roll.
- **Rejections**, one stderr line each:
  - malformed json, or a root that is not an object: the whole file is ignored (Default);
  - an unknown field: ignored, the line names it;
  - a value of the wrong type or outside its range: that field keeps the Default value, the line names the field, the
    value and the range.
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
| Gameplay | `longJumpGravFactor` | Changes what a seed and an input log produce. | A submission records the gameplay knobs in an optional `gameplayTuning` object when they differ from Original; the replay builds its world with them (Original when the key is absent). |

## Submissions

`gameplayTuning` (for example `"gameplayTuning": { "longJumpGravFactor": 0.5 }`) is the last key of a submission and
is left out entirely when the gameplay knobs equal Original, so an Original run's submission is byte-identical to
before. The submission `schema` stays **1**: the key is optional and absent for every Original run, and the json tests
pin the schema-1 key list for those runs unchanged. Tuned runs go on the same local board, with no filter.
