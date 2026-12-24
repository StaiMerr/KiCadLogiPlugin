# KiCad on the Logitech Actions Ring

A Logi Options+ plugin that puts KiCad on the Actions Ring of the **MX Master 4**. The ring follows
the editor you are in: the button that routes a track in the PCB editor draws a wire in the
schematic editor.

![The ring starts routing, switches layers, runs DRC, opens the 3D viewer and moves to the schematic editor](docs/demo.gif)

*Animation: the KiCad windows are real, the ring is redrawn.*

## Install

You need Windows, KiCad and [Logi Options+](https://www.logitech.com/software/logi-options-plus.html)
with Logi Plugin Service 6.4 or newer (update Options+ if unsure).

1. Download **`KiCad_1.0.1.lplug4`** from the
   [latest release](https://github.com/StaiMerr/KiCadLogiPlugin/releases/latest).
2. Double-click it. The Logi Plugin Service installs it in the background, usually without any message.
3. Open Logi Options+, go to **Plugins**, find **KiCad** and switch it **ON**. The plugin is not
   signed by Logitech, so it is installed switched off.
4. Open the Actions Ring settings of your mouse and turn on **Adapt to App**.
5. Open a KiCad project and open the ring.

The ring for KiCad comes ready-made. Change it in Options+ like any other profile.

### If something is wrong

| Problem | Fix |
|---|---|
| Double-click does nothing, or KiCad is not under Plugins | Options+ settings > **Restart Logi Plugin Service**, then look again |
| KiCad does not stay switched on | Turn on Developer mode: `logiplugintool devmode set true` ([LogiPluginTool](https://www.nuget.org/packages/LogiPluginTool), needs the .NET 10 SDK). It lets every unsigned plugin load, so turn it off if you stop using this one |
| The ring shows the general buttons in KiCad | Turn on **Adapt to App** |
| The ring is empty in KiCad | You already had a KiCad profile, which is never overwritten. Add the actions from **All Actions > KiCad** |
| A button only makes the mouse buzz | The action does not exist in this editor, KiCad has a dialog open, or KiCad is not in English |
| Fabrication Toolkit or iBOM does nothing | They are separate KiCad plugins, install them in KiCad's Plugin and Content Manager |

The log is in `%LOCALAPPDATA%\Logi\LogiPluginService\Logs\plugin_logs\KiCad.log`.

## What the buttons do

![Buttons of the default ring in both editors and both folders](docs/actions.svg)

| Button | PCB editor | Schematic editor |
|---|---|---|
| Route / Wire | route a track | draw a wire |
| Via / Label | place vias | place a net label |
| Rotate | scroll to rotate, press to flip | scroll to rotate, press to mirror |
| Layer / Sheet | scroll through layers, press to toggle | scroll through sheets, press for the parent sheet |
| DRC / ERC | design rules check | electrical rules check |
| Switch | go to the schematic | go to the PCB |

**Fabrication folder:** Fabrication Toolkit, Interactive HTML BOM, Gerbers, drill files, placement
file, BOM, STEP, board statistics. Works from the schematic too, as long as the board is open.

**Tools folder:** 3D viewer, fill zones, update PCB from schematic, grid (scroll), track width
(scroll), measure, properties, zoom to fit. In the schematic editor, annotate replaces fill zones
and symbol fields replace measure.

Also available in Options+ but not on the default ring: place footprint / symbol, flip board view,
cleanup tracks and vias, plot.

## Limits

- Windows only.
- KiCad has to run in **English**: menu actions are found by their label.
- Rotate, layer, grid, width and properties use KiCad's **default hotkeys**.
- Route and Wire expect the KiCad default where the first hotkey press starts the tool.
- Tested with KiCad 10.0 and Logi Plugin Service 6.5.

## Uninstall

Remove KiCad under **Plugins** in Logi Options+.

## Build it yourself

Needs the .NET 9 SDK and an installed Logi Options+. No other downloads.

    git clone https://github.com/StaiMerr/KiCadLogiPlugin
    cd KiCadLogiPlugin/src
    dotnet build                  # loads from bin\Debug through a .link file
    dotnet build -c Release       # makes bin\KiCad_<version>.lplug4

After a Debug rebuild, reload the plugin with `start loupedeck:plugin/KiCad/reload`.

- **Actions:** `src/Bindings.cs`. An action is a menu item (English label) or a KiCad hotkey.
- **Default ring:** edit and run `tools/make_profile.py`, then rebuild.
- **Version:** change it in both `KiCadPlugin.csproj` and `LoupedeckPackage.yaml`.

It works by posting KiCad's own menu commands to its window. KiCad's IPC API is not used: in KiCad
10 it cannot run schematic editor actions.

## License

[MIT](LICENSE). Not affiliated with or endorsed by KiCad or Logitech.
