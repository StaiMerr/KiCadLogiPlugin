# KiCad plugin for Logi Options+

KiCad actions for the Actions Ring of the MX Master 4. The ring follows the active editor: the same
button routes a track in the PCB editor and draws a wire in the schematic editor.

## Default ring

| Slot | PCB editor | Schematic editor |
|---|---|---|
| Route / Wire | route a track | draw a wire |
| Via / Label | place vias | net label |
| Rotate (scroll) | rotate, press to flip | rotate, press to mirror |
| Layer / Sheet (scroll) | change layer, press to toggle | change sheet, press for the parent sheet |
| DRC / ERC | run DRC | run ERC |
| Fabrication | folder: Fabrication Toolkit, iBOM, Gerbers, drill, placement, BOM, STEP, statistics | same, runs in the open board |
| Tools | folder: 3D viewer, fill zones, update PCB, grid, track width, measure, properties, zoom | annotate and symbol fields instead of zones and measure |
| Switch | go to the schematic | go to the PCB |

The mouse gives a haptic buzz when an action does not exist in the active editor.

## Build and install

Needs Windows, Logi Options+ with Logi Plugin Service 6.4 or newer and a .NET SDK (9 or newer).

    cd src
    dotnet build

The Debug build registers itself in the Logi Plugin Service through a `.link` file, so keep the
folder where it is. The service enables unsigned plugins only with Developer mode turned on
(Options+ settings, or `logiplugintool devmode set true`). Reload after a rebuild: `start loupedeck:plugin/KiCad/reload`.

## Changing things

- Actions: `src/Bindings.cs`. An action is a menu item (English label) or a default KiCad hotkey.
- Default ring: `tools/make_profile.py`, then rebuild. Options+ uses it only when there is no KiCad
  profile yet; your own changes in Options+ are never overwritten.

## Limits

- Windows only, KiCad has to run in English and scroll actions expect the default hotkeys.
- Tested with KiCad 10.0. `Fabrication Toolkit` and `Interactive HTML BOM` are separate KiCad plugins.
- Expects the KiCad default where a tool hotkey starts the tool right away (Preferences > Common).
