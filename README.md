# MicroTask
Compact macro recorder. Needs Windows 10/11 x64 and the .NET 10 SDK.

## Build
Double-click `build.bat`. Result: `publish\MicroTask.exe`.

## Use
Defaults: Record Ctrl+Alt+F9 (again to stop), Play Ctrl+Alt+F10, Stop Ctrl+Alt+F11. Rebind any action under gear > Hotkeys.
Settings (gear): speed, hotkeys, always on top, Compile to EXE.
Loaded and saved files use `.mtsk`. settings.json sits next to the exe.

## Limitations
- MicroTask and compiled EXEs need the .NET 10 Desktop Runtime on the target PC.
- A compiled EXE is a copy of MicroTask with the recording appended; speed, repeat and stop hotkey are fixed at compile time. Antivirus or SmartScreen may warn about it.
- Cannot control administrator windows unless run as administrator; secure desktop (UAC, lock screen) is blocked.
- Coordinates are absolute: keep the same screen layout and scaling.
- Recordings include everything typed, passwords too. Do not record passwords or share such files.
- Side mouse buttons and horizontal scroll are not recorded.

## Mouse Movement Mode (gear menu)
- Absolute (default): replays recorded screen positions.
- Relative: replays raw mouse deltas; clicks happen wherever the cursor is. For first-person cameras, put the cursor over the game and start with the Play hotkey. Pointer acceleration is off during playback, so desktop distances can differ from the original.
- Old (version 1) recordings work in Absolute mode only. New files need this version to open.
- Snap cursor to start position (on by default): each playback pass first moves the cursor to where the recording began.
