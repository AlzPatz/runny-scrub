# Runny Scrub

A port of the browser game at runnyscrub.com (hand-rolled JS/WebGL, kept unmodified in `runnyscrub.com/`) to a C#
desktop app on [Yak2D](https://www.nuget.org/packages/Yak2D) 1.2.2 with MiniAudioEx audio. Linux only, runs
offline, framework-dependent (.NET 10).

## Commands

Run from the repo root:

```
dotnet test RunnyScrub.slnx -p:NuGetAudit=false
dotnet run --project src/RunnyScrub
```

Every package is restored from the local NuGet cache; there is no `nuget.config` and no RuntimeIdentifier.

## Assets

The game's assets are not copied into the repo. `src/RunnyScrub/RunnyScrub.csproj` links them from
`runnyscrub.com/assets` into the build output under `assets/` (skipping `textures/Backup/` and the files whose names
have spaces), and links the font page pngs a second time under `assets/textures/fonts/` so the sprite layer can load
them as textures.

## Switches

All switches are environment variables, read once at start.

| Variable | Meaning |
|---|---|
| `RUNNY_DEBUG` | Exactly `1`: the debug smoke scene is the start scene, and Tab cycles scenes; the CRT is turned on, so the smoke scene is drawn through the CRT path (curved, lit screen with the GUI text flat on top). Anything else is off. |
| `RUNNY_SEED` | Decimal uint seed of the global mulberry32 random stream (e.g. `12345`, as the reference frames use). Unset or invalid: seeded from `RandomNumberGenerator`. |
| `RUNNY_SHOT_DIR` | Frame capture on: writes `<dir>/tick_<N>.png`, the 800×600 frame after N fixed steps. With capture on, the step loop runs at most one fixed step per rendered frame (lockstep), so the frame feedback advances once per step, as in the reference's one-render-per-step schedule. Vsync is off while capturing, so a hidden or occluded window (which GNOME throttles to 1 Hz) does not slow capture to one step per second; normal play keeps vsync on. |
| `RUNNY_SHOT_TICKS` | Comma-separated ticks to capture (bad entries ignored). |
| `RUNNY_SHOT_EXIT` | `1`: exit after the last listed capture is written. |
| `RUNNY_AUTOCLICK_TICKS` | Comma-separated ticks on which a left release is reported at the window centre. |
| `RUNNY_INPUT_SCRIPT` | Scripted mouse track, comma-separated `tick:press`, `tick:release` or `tick:move=X/Y` (game pixels, top-left), e.g. `791:move=780/270,800:press,860:release`. |

Example (from `/`, which also proves the working-directory fix):

```
cd / && RUNNY_DEBUG=1 RUNNY_SHOT_DIR=/tmp/shots RUNNY_SHOT_TICKS=5 RUNNY_SHOT_EXIT=1 <repo>/src/RunnyScrub/bin/Debug/net10.0/RunnyScrub
```

## Window

The game draws an 800×600 picture, scaled "sharp bilinear" into a resizable window: a nearest-pixel copy to the
largest whole multiple that fits, then a bilinear copy into a centred 4:3 area, with black bars on the extra axis.
The window can't be made smaller than 400×300. At start it grows to the largest whole multiple of 800×600 that fits
the monitor's usable area (minus room for the title bar). F11 or Alt+Enter toggles borderless fullscreen, and Esc
leaves it. Nothing is remembered between runs.

In a check run (any `RUNNY_SHOT_*`, `RUNNY_INPUT_SCRIPT` or `RUNNY_AUTOCLICK_TICKS` set to a non-empty value) the
window stays 800×600 and the fullscreen keys are off. Captures are always the 800×600 game image, whatever the window
size.
