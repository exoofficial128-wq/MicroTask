# MicroTask audit

**Status: not compiled or run.** No C# compiler or Windows was available. Findings come from reading the code.

## Fixed in this pass
| Problem | Cause | File | Fix and why it works |
|---|---|---|---|
| Right clicks could be skipped | Any raw button event made playback ignore hook right clicks, even if right had none | Player.cs | Raw right is used only if the file has raw right events |
| Left/right reversed with swapped buttons | Hooks report swapped buttons; SendInput swaps again | Recorder.cs | Store the physical button |
| New playback could be cancelled at once | The previous run's finish callback called Stop | Player.cs, MainWindow.cs | Callback no longer stops anything |
| Stop hotkey ignored mid-playback | Played-back Shift/Ctrl/Alt changed the key combination | MainWindow.cs | Extra-modifier variants registered while playing |
| Held Shift/Ctrl/Alt lost | All modifiers still down at stop were discarded | Recorder.cs | Kept if a click, scroll or key used them |

## Reviewed, unchanged
Timing uses recorded offsets from one monotonic clock, so it does not drift. Capture runs on its own thread. Saving writes a temporary file first.

## Tests
- `test.bat` runs 8 checks (file format, key cleanup, pixel arithmetic). **Not yet run.**
- No automated test covers hooks, injection, timing, games, cancellation or shutdown.

## Test by hand
Fast typing, key combinations, rapid and double clicks, drag, scroll, a 10-minute recording, Stop during a loop, closing during playback, camera turns.

## Remaining limitations
- Side mouse buttons are not recorded.
- Events are timestamped when processed, so a stalled PC can shift them. Windows may skip a hook that responds too slowly.
- Admin windows need MicroTask run as admin. Games may reject or reinterpret injected input.
- Clicks and camera movement come from separate Windows sources.
- The compiled EXE's Stop hotkey may fail while played-back modifiers are held; use its button or close it.
- Force-closing during Relative playback leaves pointer acceleration off until you sign out.
- Settings and autosave errors are not reported.
- Publishing stays framework-dependent: self-contained would break the under-1 MB limit.
