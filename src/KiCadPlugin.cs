[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows")]

namespace Loupedeck.KiCadPlugin
{
    using System;

    public class KiCadPlugin : Plugin
    {
        public const String Unavailable = "unavailable";

        internal KiCadWindow Window { get; }

        // The service loads the actions before it calls Load(), and they subscribe to the window.
        public KiCadPlugin() => this.Window = new KiCadWindow(message => this.Log?.Info(message));

        public override Boolean UsesApplicationApiOnly => false;

        public override Boolean HasNoApplication => false;

        public override void Load()
        {
            this.PluginEvents.AddEvent(Unavailable, "Action not available", "The action does not exist in the active KiCad editor");
            this.Window.Start();
        }

        public override void Unload() => this.Window.Dispose();

        /// <summary>Runs the action, or buzzes the mouse when it cannot run in the active editor.</summary>
        internal void Run(Bind bind, Int32 count = 1)
        {
            if (bind == null || !this.Window.Run(bind, count))
            {
                this.PluginEvents.RaiseEvent(Unavailable);
            }
        }
    }

    // Editors opened from the project manager live in kicad.exe, standalone ones in their own process.
    public class KiCadApplication : ClientApplication
    {
        protected override Boolean IsProcessNameSupported(String processName) => KiCadWindow.IsKiCad(processName);
    }
}
