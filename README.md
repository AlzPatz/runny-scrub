# Runny Scrub

[A jump only (idea was touch the phone screen) infinite runner without much content but i liked the rain. 2013-15 ish?]

The slopness:

A port of the browser game at runnyscrub.com (hand-rolled JS/WebGL, kept unmodified in `runnyscrub.com/`) to a C#
desktop app on [Yak2D](https://www.nuget.org/packages/Yak2D) 1.3.0 with MiniAudioEx audio. Linux only, runs
offline, framework-dependent (.NET 10).

## Commands

Run from the repo root:

```
dotnet test RunnyScrub.slnx -p:NuGetAudit=false
dotnet run --project src/RunnyScrub
```

Every package is restored from the local NuGet cache; there is no `nuget.config` and no RuntimeIdentifier.

Normal play runs the sim at the display's rate: each displayed frame's dt is capped at 1/30 s and split into equal steps of at most 1/60 s (a 1/30 s frame is two steps, a frame of 1/60 s or less one); check runs (any `RUNNY_SHOT_*`, `RUNNY_INPUT_SCRIPT` or `RUNNY_AUTOCLICK_TICKS`) run it at a fixed 1/60 step.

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
| `RUNNY_TUNING` | Exactly `original`: play with the Original tuning (today's look and lightning, bit for bit) and skip `runny-tuning.json`, for side-by-side comparison. Anything else is ignored. See [docs/tuning.md](docs/tuning.md). |
| `RUNNY_GRAPHICS_API` | Exactly `Vulkan` or `OpenGL`: the graphics API yak2d asks for (`StartupConfig.PreferredGraphicsApi`). Unset or anything else: the system default. Only for checking the OpenGL path; it is not a check run and does not change the tuning. |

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
size. Check runs always use the Original tuning and never read `runny-tuning.json`.

## Tuning

A normal run plays the Default tuning: in colour, with lightning about every 7 seconds, and a difficulty and speed
ramp that rises fast early and reaches its max (difficulty 0.8, 600 px/s) after 8 minutes of running; the level is
built for the speed the runner will have at each jump. The look knobs (grayscale amount, mean lightning gap), the
long-jump gravity and the ramp knobs (ramp time, start and max difficulty, start and max speed, the up-jump cap and the
curve's exponent) can be changed without a rebuild in `runny-tuning.json` next to the executable; the game only reads
it. Check runs, tests, captures and replays use the Original tuning, which is the
original game exactly. The knobs, ranges and the determinism rules are in [docs/tuning.md](docs/tuning.md).

## Controls

The game is played with the left mouse button (its release and holding it down) or Space; the menus, including the
on-screen keyboard of the name entry, are clicked with the mouse. Touch is not supported. Space on each screen:

| Screen | Space does |
|---|---|
| Click To Play | proceeds (Space is the left button there) |
| Splash | nothing |
| Main menu | Play, wherever the pointer is |
| View Champions | Back |
| Set Name | types `_` |
| End screen (the table with Re-Try and Quit) | Re-Try, wherever the pointer is |
| In game | the left button: press to jump, hold for a long jump |
| Menu transitions, the start box, the death and "Score Uploaded..." screens | nothing (a click does nothing there either) |

The Set Name screen also takes typed keys: A-Z (always upper case) and 0-9 (number row or keypad), Backspace deletes,
Enter (or keypad Enter) is O.K., Esc is Cancel. Names stop at 12 characters, typed or clicked; a longer name saved
by an older version is shown as it is. Keys are read by position (no keyboard-layout awareness) and don't repeat when
held.

The window's keys: F11 or Alt+Enter (borderless fullscreen), Esc (leave fullscreen; not while typing a name, where
Esc is Cancel), and Tab, which skips to the next scene only with `RUNNY_DEBUG=1` (a hard audio cut).

The game loads no sounds (`game.js:43` loads none). If the audio device can't be started anyway, the app prints one
`audio unavailable:` line on stderr and runs silent.

## Release

```
bash packaging/publish.sh [outdir]
```

builds the framework-dependent Linux release into `outdir` (default `dist/runny-scrub`), from any working directory.
The target machine needs the .NET 10 runtime (package `dotnet-runtime-10.0`; on Fedora:
`sudo dnf install dotnet-runtime-10.0`). The script only empties a folder that is empty or that it published before
(marked by `.runny-scrub-release`); any other folder is refused with exit 2. Only the Linux native libraries are kept.

- Run the game with `dist/runny-scrub/runny-scrub` (it also works through a symlink).
- `bash dist/runny-scrub/install-desktop.sh` adds a per-user app-menu entry
  (`$XDG_DATA_HOME/applications/runny-scrub.desktop`, else `~/.local/share/applications/runny-scrub.desktop`) for
  that release folder; `bash dist/runny-scrub/install-desktop.sh --uninstall` removes it. No root needed.
- The menu icon is the title logo `runnyscrub.com/assets/textures/rsTitle512x256.png`, copied as `runny-scrub.png`.
- The version, 1.0.0, comes from `src/RunnyScrub/RunnyScrub.csproj`.

## Where scores live

The data folder is `$XDG_DATA_HOME/runny-scrub` when `XDG_DATA_HOME` is set and not empty, else
`~/.local/share/runny-scrub` (`LocalFileScoreBoard.DefaultFolder`). It holds:

| File | What it is |
|---|---|
| `scores.json` | every finished run (the local score board) |
| `token` | this install's identity |
| `name` | the chosen player name |

How an online score board could replace it is in [docs/online-highscores.md](docs/online-highscores.md).

## Porting notes (the Q list)

The port follows the JS line for line, but fixes its known bugs on purpose. Each one has a Q-number, cited in the code
comments where it applies. The list starts from the P0 survey's known bugs (Q1–Q24); Q25–Q29 were found later.

| Q | JS | What it was | What the port does |
|---|---|---|---|
| Q1 | `frametimer.js:18-31` | dt unclamped: a tab-away gives a huge step and the runner passes through walls | fixed: fixed 1/60 step with a 100 ms cap (`FixedStepClock`) |
| Q2 | `sound.js:89`, `:102` | `fadeOut` calls `fadeIn`; `setloop` reads an undefined `volume` | not ported: the game loads no sounds |
| Q3 | `splashscreen.js:178-179` | `inTime`/`outTime` computed from an undefined field (NaN, unused) | fixed: the fields are dropped (`SplashScene`) |
| Q4 | `effects.js:196` | `setBlur` passes `effectState_Init.movie` (undefined) for `oldmovie` | fixed: passes `oldmovie` (`Effects`) |
| Q5 | `effects.js:568` | `rollacc = rollaccMIN = …` overwrites the minimum | dormant code, not ported |
| Q6 | `effects.js:335` | `setExplicitEffectsMix` overwrites the blended blur amount | unused, not ported |
| Q7 | `input.js:221,229,237` | the touch handlers use an undefined `rect` and throw | touch dropped |
| Q8 | `gamelogic.js:321,348` | no score: `999` hard-coded | fixed: score = round(1000·[ln(1+d/16000) + ln(1+t/34) + ln(1+p/20)]) (`ScoreFormula`, A4) |
| Q9 | `mainscreen.js:166` | difficulty fixed at 0.3; it never gets harder | kept |
| Q10 | `gamelogic.js:332` | `game_end` waits on `havekey`; a lost tick hangs the death screen | fixed: the run is submitted on the first `game_end` update |
| Q11 | `gamelogic.js:126-136` | a failed session start hangs on the message box | fixed: the NAK text, then `server_transtomenu` back to the menu |
| Q12 | `director.js:532` | the password entry's Cancel goes to `newuser_out` | gone with the login |
| Q13 | `director.js:1559-1565` | cases `"highscores"`/`"highscores_out"` never match | fixed: matches `"highscore"`/`"highscore_out"` |
| Q14 | `director.js:2070` | "What is this?" inactive, info states empty | kept inactive |
| Q15 | `additionalscenary.js:179` | the spotlight's `draw` returns at once | kept (nothing drawn) |
| Q16 | `environment.js:194-196` | the bolt type is forced to close; far lightning unimplemented | kept: close lightning only |
| Q17 | `platformbuilder.js:256` | the intro filler slot can overwrite a live platform | kept (all 25 slots are snapshotted) |
| Q18 | `gamelogic.js:252`, `director.js:1350` | intro timer and menu scroll use per-frame amounts | exact under the fixed step |
| Q19 | `crtShadowMask.png` | the 64×16 shadow mask was thought NPOT (clamped) | withdrawn: 64×16 is POT, it tiles |
| Q20 | `gamelogic.js:234` | the author's "This should not be minus!!" on `− c_halfwidth` | kept |
| Q21 | `director.js:2100,2123` | "NN FPS" readout on the menus | kept, reads 60 (A8) |
| Q22 | `effectscontroller.js:31-37` | shockwaves stay GAMEONLY after the first game | kept |
| Q23 | todos | unidentified todos ("Wrong way jumping moves the background", …) | nothing changed |
| Q24 | `character.js:353` | bitwise `&` in a boolean test | ported as `&&` (same result) |
| Q25 | `director.js:1316` | `checkAndSetButtons` skipped on `highscore_out → main` | fixed: run there too |
| Q26 | `platformbuilder.js:585` | the "random" trend reads the never-set `working_randdrection` | fixed: one `WorkingRandDirection` field |
| Q27 | canvas + blend | double-premultiplied alpha | fixed: correct straight alpha (`AlphaModel.Correct`; expected difference E1); FadeLook: the fade, cross-fade and translucent-GUI look are matched by shaping the fade inputs (`FadeLook`), the alpha model unchanged; translucent GUI sprites darken their colour by their own alpha (option B) |
| Q28 | `ppMax.frag:232-241` | the colour transition's b² alpha-over | a lerp (A5; expected difference E3); FadeLook dips the base colour mid-transition (`FadeLook.Dip`), the lerp unchanged |
| Q29 | `environment.js:315` | `sortFracs` swaps on `>=`, so two equal adjacent bolt fractions swap forever and the game hangs on a bolt | fixed: swaps on `>` (`WorldEnvironment.SortFracs`); every sort that ended before gives the same result |
