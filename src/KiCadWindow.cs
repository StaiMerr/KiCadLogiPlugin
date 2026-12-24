namespace Loupedeck.KiCadPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Text;
    using System.Threading;

    internal enum Editor { None, Pcb, Schematic, Other }

    /// <summary>Follows the active KiCad window and runs menu items and hotkeys in it.</summary>
    internal sealed class KiCadWindow : IDisposable
    {
        private readonly Action<String> _log;
        private readonly Timer _timer;
        private IntPtr _foreground;
        private IntPtr _window;

        public Editor Editor { get; private set; }

        public event Action EditorChanged;

        public KiCadWindow(Action<String> log)
        {
            this._log = log;
            // ponytail: polling; SetWinEventHook needs a message loop. 250 ms is faster than opening the ring.
            this._timer = new Timer(_ => this.OnTimer());
        }

        public void Start() => this._timer.Change(0, 250);

        private void OnTimer()
        {
            try
            {
                this.Poll();
            }
            catch (Exception e)
            {
                this._log(e.ToString()); // An exception on a timer thread would take the whole service down.
            }
        }

        public void Dispose() => this._timer.Dispose();

        public static Boolean IsKiCad(String process) =>
            process != null && new[] { "kicad", "pcbnew", "eeschema" }.Contains(process, StringComparer.OrdinalIgnoreCase);

        public Boolean Run(Bind bind, Int32 count)
        {
            this.Poll();

            var target = bind.Target == Editor.None || bind.Target == this.Editor ? this._window : this.Find(bind.Target);
            if (target == IntPtr.Zero)
            {
                this._log($"{bind.Label}: no open {bind.Target} window");
                return false;
            }

            if (!IsWindowEnabled(target))
            {
                this._log($"{bind.Label}: KiCad is waiting in a dialog");
                return false;
            }

            if (GetForegroundWindow() != target)
            {
                SetForegroundWindow(target);
            }

            if (bind.Menu == null)
            {
                return this.SendKeys(target, bind, count);
            }

            return this.RunMenu(target, bind.Menu)
                && (!bind.DropFirstPoint || this.SendKeys(target, Bind.Hotkey(bind.Label, bind.Icon, Key.Escape), 1));
        }

        private Boolean RunMenu(IntPtr window, String item)
        {
            var id = FindMenuItem(GetMenu(window), item);
            if (id == 0)
            {
                this._log($"Menu item '{item}' not found (is KiCad set to English?)");
                return false;
            }

            const UInt32 WM_COMMAND = 0x111;
            // Posted, not sent: KiCad opens modal dialogs from the handler.
            return PostMessage(window, WM_COMMAND, (IntPtr)id, IntPtr.Zero);
        }

        private Boolean SendKeys(IntPtr window, Bind bind, Int32 count)
        {
            // The ring overlay may need a moment to hand the focus back. Never type into another window.
            for (var i = 0; GetForegroundWindow() != window; i++)
            {
                if (i == 20)
                {
                    this._log($"{bind.Label}: KiCad did not get the focus, key not sent");
                    return false;
                }

                Thread.Sleep(10);
            }

            FocusCanvas(window);

            const UInt32 KEYEVENTF_KEYUP = 2;
            var keys = bind.Modifiers.Append(bind.Key).ToArray();
            for (var i = 0; i < count; i++)
            {
                foreach (var key in keys)
                {
                    Press(key, 0);
                }

                foreach (var key in keys.Reverse())
                {
                    Press(key, KEYEVENTF_KEYUP);
                }
            }

            return true;
        }

        /// <summary>KiCad ignores hotkeys while a toolbar or side panel holds the keyboard focus.</summary>
        private static void FocusCanvas(IntPtr window)
        {
            var canvas = IntPtr.Zero;
            EnumChildWindows(window, (child, _) =>
            {
                var name = new StringBuilder(64);
                GetClassName(child, name, name.Capacity);
                if (name.ToString() == "wxGLCanvas" && IsWindowVisible(child))
                {
                    canvas = GetParent(child); // the panel KiCad itself focuses; numpad + is lost on the inner canvas
                }

                return canvas == IntPtr.Zero;
            }, IntPtr.Zero);

            var thread = GetWindowThreadProcessId(window, out var _);
            if (canvas != IntPtr.Zero && AttachThreadInput(GetCurrentThreadId(), thread, true))
            {
                SetFocus(canvas);
                AttachThreadInput(GetCurrentThreadId(), thread, false);
            }
        }

        private static void Press(Key key, UInt32 flags)
        {
            const UInt32 KEYEVENTF_EXTENDEDKEY = 1;
            var extended = key is Key.PageUp or Key.PageDown or Key.Home or Key.Up ? KEYEVENTF_EXTENDEDKEY : 0;
            keybd_event((Byte)key, (Byte)MapVirtualKey((UInt32)key, 0), flags | extended, UIntPtr.Zero);
        }

        private void Poll()
        {
            var window = GetForegroundWindow();
            if (window == this._foreground)
            {
                return;
            }

            this._foreground = window;
            var editor = GetEditor(window);
            if (editor == Editor.None)
            {
                return; // Another application, a dialog or the ring itself: keep the last KiCad window.
            }

            this._window = window;
            if (editor != this.Editor)
            {
                this.Editor = editor;
                this._log($"Active editor: {editor}");
                this.EditorChanged?.Invoke();
            }
        }

        private static Editor GetEditor(IntPtr window)
        {
            if (GetMenu(window) == IntPtr.Zero)
            {
                return Editor.None; // Dialogs, such as the DRC list, belong to the editor behind them.
            }

            GetWindowThreadProcessId(window, out var pid);
            try
            {
                using var process = Process.GetProcessById((Int32)pid);
                if (!IsKiCad(process.ProcessName))
                {
                    return Editor.None;
                }
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                return Editor.None; // The process has just exited.
            }

            var title = new StringBuilder(512);
            GetWindowText(window, title, title.Capacity);
            return title.ToString() switch
            {
                var t when t.EndsWith("PCB Editor", StringComparison.Ordinal) => Editor.Pcb,
                var t when t.EndsWith("Schematic Editor", StringComparison.Ordinal) => Editor.Schematic,
                _ => Editor.Other,
            };
        }

        /// <summary>Finds an open editor, preferring the KiCad instance used last.</summary>
        private IntPtr Find(Editor editor)
        {
            var found = new List<IntPtr>();
            EnumWindows((window, _) =>
            {
                if (IsWindowVisible(window) && GetEditor(window) == editor)
                {
                    found.Add(window);
                }

                return true;
            }, IntPtr.Zero);

            GetWindowThreadProcessId(this._window, out var current);
            return found.OrderByDescending(w => { GetWindowThreadProcessId(w, out var pid); return pid == current; }).FirstOrDefault();
        }

        private static UInt32 FindMenuItem(IntPtr menu, String item)
        {
            const UInt32 MF_BYPOSITION = 0x400;
            for (var i = 0; i < GetMenuItemCount(menu); i++)
            {
                var submenu = GetSubMenu(menu, i);
                if (submenu != IntPtr.Zero)
                {
                    var id = FindMenuItem(submenu, item);
                    if (id != 0)
                    {
                        return id;
                    }

                    continue;
                }

                var text = new StringBuilder(256);
                GetMenuString(menu, (UInt32)i, text, text.Capacity, MF_BYPOSITION);
                if (Normalize(text.ToString()) == item)
                {
                    return GetMenuItemID(menu, i);
                }
            }

            return 0;
        }

        // "Update PCB from Schematic…\tF8" -> "Update PCB from Schematic"
        private static String Normalize(String text) => text.Split('\t', '\n')[0].Replace("&", "").TrimEnd('.', '…', ' ');

        private delegate Boolean EnumWindowsProc(IntPtr window, IntPtr param);

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern Boolean SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern UInt32 GetWindowThreadProcessId(IntPtr window, out UInt32 pid);
        [DllImport("user32.dll")] private static extern Boolean EnumWindows(EnumWindowsProc callback, IntPtr param);
        [DllImport("user32.dll")] private static extern Boolean EnumChildWindows(IntPtr window, EnumWindowsProc callback, IntPtr param);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern Int32 GetClassName(IntPtr window, StringBuilder name, Int32 size);
        [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr window);
        [DllImport("user32.dll")] private static extern Boolean AttachThreadInput(UInt32 from, UInt32 to, Boolean attach);
        [DllImport("kernel32.dll")] private static extern UInt32 GetCurrentThreadId();
        [DllImport("user32.dll")] private static extern Boolean IsWindowEnabled(IntPtr window);
        [DllImport("user32.dll")] private static extern Boolean IsWindowVisible(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern Int32 GetWindowText(IntPtr window, StringBuilder text, Int32 size);
        [DllImport("user32.dll")] private static extern IntPtr GetMenu(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetSubMenu(IntPtr menu, Int32 position);
        [DllImport("user32.dll")] private static extern Int32 GetMenuItemCount(IntPtr menu);
        [DllImport("user32.dll")] private static extern UInt32 GetMenuItemID(IntPtr menu, Int32 position);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern Int32 GetMenuString(IntPtr menu, UInt32 item, StringBuilder text, Int32 size, UInt32 flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern Boolean PostMessage(IntPtr window, UInt32 message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern void keybd_event(Byte key, Byte scan, UInt32 flags, UIntPtr extra);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr window);
        [DllImport("user32.dll")] private static extern UInt32 MapVirtualKey(UInt32 code, UInt32 mapType);
    }
}
