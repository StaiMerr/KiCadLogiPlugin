namespace Loupedeck.KiCadPlugin
{
    using System;

    public class KiCadCommand : PluginDynamicCommand
    {
        public KiCadCommand()
        {
            foreach (var (id, action) in Bindings.Commands)
            {
                this.AddParameter(id, action.Name, action.Group);
            }
        }

        private KiCadPlugin KiCad => (KiCadPlugin)this.Plugin;

        private Bind Current(String id) =>
            id != null && Bindings.Commands.TryGetValue(id, out var action) ? action.For(this.KiCad.Window?.Editor ?? Editor.None) : null;

        protected override Boolean OnLoad()
        {
            this.KiCad.Window.EditorChanged += this.ActionImageChanged;
            return true;
        }

        protected override void RunCommand(String actionParameter) => this.KiCad.Run(this.Current(actionParameter));

        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) =>
            this.Current(actionParameter)?.Label ?? (actionParameter != null && Bindings.Commands.TryGetValue(actionParameter, out var a) ? a.Name : "KiCad");

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
            actionParameter != null && Bindings.Commands.TryGetValue(actionParameter, out var action)
                ? Icons.Load(this.Plugin, (this.Current(actionParameter) ?? action.Pcb ?? action.Sch).Icon)
                : null;
    }

    public class KiCadScroll : PluginDynamicAdjustment
    {
        public KiCadScroll() : base(true)
        {
            foreach (var (id, scroll) in Bindings.Scrolls)
            {
                this.AddParameter(id, scroll.Name, "Scroll");
            }
        }

        private KiCadPlugin KiCad => (KiCadPlugin)this.Plugin;

        private Editor Editor => this.KiCad.Window?.Editor ?? Editor.None;

        protected override Boolean OnLoad()
        {
            this.KiCad.Window.EditorChanged += this.ActionImageChanged;
            return true;
        }

        protected override void ApplyAdjustment(String actionParameter, Int32 diff)
        {
            if (diff != 0 && actionParameter != null && Bindings.Scrolls.TryGetValue(actionParameter, out var scroll))
            {
                // A fast flick must not queue dozens of key presses.
                this.KiCad.Run((diff > 0 ? scroll.Up : scroll.Down).For(this.Editor), Math.Min(Math.Abs(diff), 4));
            }
        }

        protected override void RunCommand(String actionParameter)
        {
            if (actionParameter != null && Bindings.Scrolls.TryGetValue(actionParameter, out var scroll))
            {
                this.KiCad.Run(scroll.Press.For(this.Editor));
            }
        }

        protected override String GetAdjustmentDisplayName(String actionParameter, PluginImageSize imageSize) =>
            actionParameter != null && Bindings.Scrolls.TryGetValue(actionParameter, out var scroll) ? scroll.Up.For(this.Editor)?.Label ?? scroll.Name : "KiCad";

        protected override BitmapImage GetAdjustmentImage(String actionParameter, PluginImageSize imageSize) =>
            actionParameter != null && Bindings.Scrolls.TryGetValue(actionParameter, out var scroll)
                ? Icons.Load(this.Plugin, (scroll.Up.For(this.Editor) ?? scroll.Up.Pcb).Icon)
                : null;
    }

    internal static class Icons
    {
        public static BitmapImage Load(Plugin plugin, String name) => BitmapImage.FromResource(plugin.Assembly, name + ".svg");
    }
}
