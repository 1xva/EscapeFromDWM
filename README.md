# EscapeFromDWM

Windows counterpart to Waylandcraft.

A mod for Single Player Tarkov (SPT) that renders Windows desktop windows into 3D space inside the game. Screens can be mounted in the Hideout or carried around in raids, controlled with a mouse and keyboard without switching via Alt+Tab.

## Features

- Renders Windows application windows and monitors onto 3D planes inside the game.
- Window capture via uWindowCapture (WGC / PrintWindow).
- 3D screen controls: move, change distance, scale, snap to walls.
- Focus Mode (F7) with full focus and input redirection to the selected window.
- Background clicks and scrolling via PostMessage without losing focus.
- Auto-spawns new File Explorer windows as separate 3D screens and removes them on close.
- Saves and loads screen layouts in hideout_layout.txt.
- Custom shader with brightness, opacity, gamma, and depth clipping options.
- HUD mode (screen follows the player camera).

## Requirements

- Windows 10 (1903+) or Windows 11.
- SPT 4.0.x (EFT 0.16.9, Unity 2022.3.43f1 Mono, BepInEx 5.4.x). Some day will be updated to 4.1.x.
- Game display mode must be Borderless Window (in Exclusive Fullscreen, focus switching will minimize the game).
- A second monitor or a virtual display is required for Focus Mode.

## Installation

1. Download a release.
2. Place `EscapeFromDWM.dll` into `BepInEx/plugins/EscapeFromDWM/`.
3. Place `uWindowCapture.dll` into `EscapeFromTarkov_Data/Plugins/x86_64/`.
4. Place `EscapeFromDWM.bundle` into `BepInEx/plugins/EscapeFromDWM/` alongside `EscapeFromDWM.dll.`
Do not load `uWindowCapture.dll` manually via LoadLibrary. The DLL must stay in `EscapeFromTarkov_Data/Plugins/x86_64/`, otherwise Unity will crash on DX11.

## Controls

- `F7`: enter or exit Focus Mode (redirects input to the window under crosshair).
- `F8`: grab or drop a 3D screen (placement mode).
- `F9`: open or close the screen and window menu.
- `R`: snap screen to walls (in placement mode).
- `Mouse wheel`: distance (in F8) or scroll the window (when looking at a screen).
- `Shift + Mouse wheel`: screen scale (in F8).
- `LMB / RMB / MMB`: click the 3D screen without F7.

Keybinds can be changed in the BepInEx config (`com.EscapeFromDWM.spt.cfg`).

## Building

Targets netstandard2.1. Builds in Visual Studio 2022 or via dotnet CLI.

```bash
dotnet build -c Release
```

After build, the `CopyToSPT` target copies `EscapeFromDWM.dll` to plugins and `Native/uWindowCapture.dll` to `EscapeFromTarkov_Data/Plugins/x86_64`.

## Known Quirks

- `F7` is registered via `RegisterHotKey` because games with exclusive input (Dark Souls Remastered, for example) block `GetAsyncKeyState` and keyboard hooks.
- Entering or exiting Focus Mode can cause a brief stutter due to synchronous `SetForegroundWindow` and enumerating OS windows on entry.
- Layout is stored in `hideout_layout.txt` next to the plugin DLL.

## License

MIT. See the LICENSE file.

## Credits

- hecomi for the uWindowCapture library (MIT). [github.com/hecomi/uWindowCapture](https://github.com/hecomi/uWindowCapture)
- BepInEx team.
