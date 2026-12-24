namespace Loupedeck.KiCadPlugin
{
    using System;
    using System.Collections.Generic;

    // Windows virtual key codes.
    internal enum Key : Byte
    {
        Shift = 0x10, Ctrl = 0x11, Alt = 0x12, Escape = 0x1B, PageUp = 0x21, PageDown = 0x22, Home = 0x24, Up = 0x26,
        E = 0x45, F = 0x46, M = 0x4D, N = 0x4E, R = 0x52, U = 0x55, V = 0x56, W = 0x57, X = 0x58,
        Add = 0x6B, Subtract = 0x6D,
    }

    /// <summary>What an action does in one editor: a menu item (English label) or a default KiCad hotkey.</summary>
    internal sealed record Bind(String Label, String Icon)
    {
        public String Menu { get; init; }
        public Key Key { get; init; }
        public Key[] Modifiers { get; init; } = Array.Empty<Key>();

        /// <summary>Editor the action belongs to; None means the active window.</summary>
        public Editor Target { get; init; }

        /// <summary>
        /// The tool starts drawing under the mouse at once; Escape drops that first point and keeps the tool selected.
        /// </summary>
        // ponytail: assumes KiCad's default "first hotkey starts the tool"; with it off, Escape would leave the tool.
        public Boolean DropFirstPoint { get; init; }

        public static Bind Item(String label, String icon, String menu, Editor target = Editor.None) => new(label, icon) { Menu = menu, Target = target };

        public static Bind Hotkey(String label, String icon, Key key, params Key[] modifiers) => new(label, icon) { Key = key, Modifiers = modifiers };
    }

    internal sealed record SmartAction(String Name, String Group, Bind Pcb, Bind Sch, Bind Other = null)
    {
        public Bind For(Editor editor) => editor switch
        {
            Editor.Pcb => this.Pcb,
            Editor.Schematic => this.Sch,
            _ => this.Other,
        };
    }

    internal sealed record SmartScroll(String Name, SmartAction Up, SmartAction Down, SmartAction Press);

    internal static class Bindings
    {
        private const String Smart = "Smart (PCB + schematic)";
        private const String Pcb = "PCB";
        private const String Output = "Fabrication";

        private static SmartAction Both(String name, Bind pcb, Bind sch, Bind other = null) => new(name, Smart, pcb, sch, other);

        // Works from any KiCad window as long as the board is open.
        private static SmartAction Board(String name, String icon, String menu, String group = Output)
        {
            var bind = Bind.Item(name, icon, menu, Editor.Pcb);
            return new(name, group, bind, bind, bind);
        }

        public static readonly IReadOnlyDictionary<String, SmartAction> Commands = new Dictionary<String, SmartAction>
        {
            ["route"] = Both("Route / Wire", Bind.Item("Route Track", "route", "Route Single Track") with { DropFirstPoint = true }, Bind.Item("Draw Wire", "wire", "Draw Wires") with { DropFirstPoint = true }),
            ["via"] = Both("Via / Label", Bind.Item("Place Via", "via", "Place Vias"), Bind.Item("Net Label", "label", "Place Net Labels")),
            ["part"] = Both("Footprint / Symbol", Bind.Item("Place Footprint", "footprint", "Place Footprints"), Bind.Item("Place Symbol", "symbol", "Place Symbols")),
            ["check"] = Both("DRC / ERC", Bind.Item("Run DRC", "check", "Design Rules Checker"), Bind.Item("Run ERC", "check", "Electrical Rules Checker")),
            ["switch"] = Both("Switch PCB / Schematic", Bind.Item("To Schematic", "to-sch", "Switch to Schematic Editor"), Bind.Item("To PCB", "to-pcb", "Switch to PCB Editor"), Bind.Item("Open PCB", "to-pcb", "PCB Editor")),
            ["fill"] = Both("Fill Zones / Annotate", Bind.Item("Fill Zones", "zone", "Fill All Zones"), Bind.Item("Annotate", "annotate", "Annotate Schematic")),
            ["update"] = Both("Update PCB from Schematic", Bind.Item("Update PCB", "update", "Update PCB from Schematic"), Bind.Item("Update PCB", "update", "Update PCB from Schematic")),
            ["properties"] = Both("Properties", Bind.Hotkey("Properties", "properties", Key.E), Bind.Hotkey("Properties", "properties", Key.E)),
            ["fit"] = Both("Zoom to Fit", Bind.Item("Zoom to Fit", "fit", "Zoom to Fit"), Bind.Item("Zoom to Fit", "fit", "Zoom to Fit")),
            ["measure"] = Both("Measure / Symbol Fields", Bind.Item("Measure", "measure", "Measure Tool"), Bind.Item("Symbol Fields", "bom", "Bulk Edit Symbol Fields")),
            ["3d"] = Board("3D Viewer", "3d", "3D Viewer", Pcb),
            ["flipboard"] = Board("Flip Board View", "mirror", "Flip Board View", Pcb),
            ["stats"] = Board("Board Statistics", "stats", "Show Board Statistics", Pcb),
            ["cleanup"] = Board("Cleanup Tracks & Vias", "cleanup", "Cleanup Tracks  Vias", Pcb),
            ["gerber"] = Board("Gerbers", "gerber", "Gerbers (.gbr)"),
            ["drill"] = Board("Drill Files", "drill", "Drill Files (.drl)"),
            ["pos"] = Board("Placement File", "pos", "Component Placement (.pos, .gbr)"),
            ["bom"] = Both("Bill of Materials", Bind.Item("BOM", "bom", "Bill of Materials"), Bind.Item("BOM", "bom", "Generate Bill of Materials")),
            ["step"] = Board("Export STEP", "3d", "STEP/GLB/BREP/XAO/PLY/STL"),
            ["plot"] = Both("Plot (PDF)", Bind.Item("Plot", "plot", "Plot"), Bind.Item("Plot", "plot", "Plot")),
            // Third-party KiCad plugins; the actions buzz when the plugin is not installed.
            ["jlc"] = Board("Fabrication Toolkit", "fab", "Fabrication Toolkit"),
            ["ibom"] = Board("Interactive HTML BOM", "ibom", "Generate Interactive HTML BOM"),
        };

        private static SmartAction Keys(Bind pcb, Bind sch) => new(null, null, pcb, sch);

        public static readonly IReadOnlyDictionary<String, SmartScroll> Scrolls = new Dictionary<String, SmartScroll>
        {
            ["rotate"] = new("Rotate (press: flip / mirror)",
                Keys(Bind.Hotkey("Rotate / Flip", "rotate", Key.R, Key.Shift), Bind.Hotkey("Rotate / Mirror", "rotate", Key.R, Key.Shift)),
                Keys(Bind.Hotkey("Rotate / Flip", "rotate", Key.R), Bind.Hotkey("Rotate / Mirror", "rotate", Key.R)),
                Keys(Bind.Hotkey("Flip", "mirror", Key.F), Bind.Hotkey("Mirror", "mirror", Key.X))),
            ["layer"] = new("Layer / Sheet (press: toggle layer / parent sheet)",
                Keys(Bind.Hotkey("Layer", "layers", Key.Subtract), Bind.Hotkey("Sheet", "sheets", Key.PageUp)),
                Keys(Bind.Hotkey("Layer", "layers", Key.Add), Bind.Hotkey("Sheet", "sheets", Key.PageDown)),
                Keys(Bind.Hotkey("Toggle Layer", "layers", Key.V), Bind.Hotkey("Parent Sheet", "sheets", Key.Up, Key.Alt))),
            ["grid"] = new("Grid (press: units)",
                Keys(Bind.Hotkey("Grid", "grid", Key.N), Bind.Hotkey("Grid", "grid", Key.N)),
                Keys(Bind.Hotkey("Grid", "grid", Key.N, Key.Shift), Bind.Hotkey("Grid", "grid", Key.N, Key.Shift)),
                Keys(Bind.Hotkey("Units", "grid", Key.U, Key.Ctrl), Bind.Hotkey("Units", "grid", Key.U, Key.Ctrl))),
            ["width"] = new("Track Width (PCB)",
                Keys(Bind.Hotkey("Track Width", "width", Key.W), null),
                Keys(Bind.Hotkey("Track Width", "width", Key.W, Key.Shift), null),
                Keys(null, null)),
        };
    }
}
