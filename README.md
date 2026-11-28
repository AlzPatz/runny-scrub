# Runny Scrub

A port of an approx 2013-2015 infinite runner in JS/WebGL. Original website was: runnyscrub.com.

Desktop app on [Yak2D](https://www.nuget.org/packages/Yak2D) 1.3.0 with MiniAudioEx audio. Linux only, runs
offline, framework-dependent (.NET 10).

Typed by hand, designed by brain lol.

Originally for web / phone screens and one button / touch input method (boring).

Old source kept unmodified in `runnyscrub.com/`) to a C#

Game has no sound.

## Window

The game draws an 800×600 picture, scaled "sharp bilinear" into a resizable window: a nearest-pixel copy to the
largest whole multiple that fits, then a bilinear copy into a centred 4:3 area, with black bars on the extra axis.
The window can't be made smaller than 400×300. At start it grows to the largest whole multiple of 800×600 that fits
the monitor's usable area (minus room for the title bar). F11 or Alt+Enter toggles borderless fullscreen, and Esc
leaves it. Nothing is remembered between runs.

## Controls

The game is played with the left mouse button (its release and holding it down) or Space; the menus, including the
on-screen keyboard of the name entry, are clicked with the mouse. Touch is not supported. Space on each screen:

## Release

```
bash packaging/publish.sh [outdir]
``'
