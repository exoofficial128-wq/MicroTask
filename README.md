# MicroTask

A lightweight Windows macro recorder that records and replays mouse and keyboard input.

**Requirements:** Windows 10/11 x64 and .NET 10 SDK to build.

## Build

Double-click `build.bat`.

Output: `publish\MicroTask.exe`.

## Use

Default hotkeys:
- Record / Stop Recording: `Ctrl+Alt+F9`
- Play: `Ctrl+Alt+F10`
- Stop Playback: `Ctrl+Alt+F11`

Rebind actions under **Settings → Hotkeys**.

Settings include playback speed, hotkeys, always on top, mouse movement mode, and Compile to EXE.

Recordings use the `.mtsk` format. Settings are stored in `settings.json` next to the executable.

## Mouse Movement Modes

Choose between two modes under **Settings → Mouse Movement Mode**.

- **Absolute Positioning (default):** Replays the exact recorded screen coordinates.
- **Relative Movement:** Replays raw mouse movement deltas instead of fixed screen positions. Useful for first-person camera movement in games. For best results, put the cursor over the game and start playback using the Play hotkey.

Pointer acceleration is disabled during relative playback, so desktop cursor distances may differ from the original recording.

New recordings store both movement types, allowing you to switch modes after recording.

**Snap Cursor to Start Position:** Enabled by default. Moves the cursor to the recording's starting position before each playback pass.

Older version 1 recordings support Absolute Positioning only.

## Limitations

- MicroTask and compiled EXEs require the .NET 10 Desktop Runtime on the target PC.
- Compiled EXEs contain the recording and have playback speed, repeat, and stop hotkey fixed at compile time.
- Antivirus or SmartScreen may display warnings.
- Administrator windows require MicroTask to run as administrator. Secure desktop screens, including UAC prompts and lock screens, cannot be controlled.
- Side mouse buttons and horizontal scrolling are not recorded.
- Recordings capture everything typed, including passwords. Never record passwords or share sensitive recordings.

## License

MIT License.
