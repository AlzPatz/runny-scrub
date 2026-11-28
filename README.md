# Runny Scrub

A port of an approx 2013-2015 infinite runner in JS/WebGL. Original website was: runnyscrub.com.

Desktop app on [Yak2D](https://www.nuget.org/packages/Yak2D) 1.3.0 with MiniAudioEx audio. Linux only, runs
offline, framework-dependent (.NET 10).

Typed by hand, designed by brain lol.

Originally for web / phone screens and one button / touch input method (boring).

Old source kept unmodified in `runnyscrub.com/`) to a C#

Game has no sound.

## What it is

Runny Scrub is an infinite runner. The runner crosses the rooftops of a city skyline in the rain, drawn through a
curved CRT screen: press the left mouse button or Space to jump, and hold it for a long jump. Lightning strikes every
few seconds. The run ends when the runner misses a roof and falls; the score comes from the distance, the time and the
number of platforms, and the end screen shows it with your best and the top five. The game was a web page; this
repo keeps it playing as a standalone app, with the scores kept on this machine.

## Screenshots

| | |
|---|---|
| ![Main menu](docs/screenshots/01-menu.png) | ![A long jump between rooftops in the rain](docs/screenshots/02-long-jump.png) |
| Main menu | A long jump between rooftops, in the rain |
| ![A lightning strike](docs/screenshots/03-lightning.png) | ![The death message during a lightning strike](docs/screenshots/04-scrubbed-out-dead.png) |
| A lightning strike | Scrubbed out dead |
| ![End screen with score, best and champions](docs/screenshots/05-end-screen.png) | ![Set Name with the on-screen keyboard](docs/screenshots/06-set-name.png) |
| The end screen: score, best and champions | Set Name, with the on-screen keyboard |

All six are the 800×600 game image in the normal (Default) tuning.

## Window

The game draws an 800×600 picture, scaled "sharp bilinear" into a resizable window: a nearest-pixel copy to the
largest whole multiple that fits, then a bilinear copy into a centred 4:3 area, with black bars on the extra axis.
The window can't be made smaller than 400×300. At start it grows to the largest whole multiple of 800×600 that fits
the monitor's usable area (minus room for the title bar). F11 or Alt+Enter toggles borderless fullscreen, and Esc
leaves it. Nothing is remembered between runs.

## Controls

The game is played with the left mouse button (its release and holding it down) or Space; the menus, including the
on-screen keyboard of the name entry, are clicked with the mouse. Touch is not supported. Space on each screen:
