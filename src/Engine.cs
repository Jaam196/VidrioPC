// VidrioPC - motor: aplica opacidad, estilos DWM y decoraciones a la barra, Inicio, Explorador y ventanas
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace VidrioPC
{
    class Engine
    {
        class LayerState { public byte Alpha; public bool Foreign; }
        public enum DecorKind { Window, Taskbar, Start }

        public Config Cfg;
        public bool Paused;
        public readonly Dictionary<IntPtr, int> Overrides = new Dictionary<IntPtr, int>();
        /// Ultimo programa con ventana normal que estuvo en primer plano (para el menu del icono)
        public string LastAppProc = "";

        readonly Dictionary<IntPtr, LayerState> layers = new Dictionary<IntPtr, LayerState>();
        readonly Dictionary<IntPtr, string> styled = new Dictionary<IntPtr, string>();
        readonly Dictionary<uint, string> procNames = new Dictionary<uint, string>();
        readonly Dictionary<IntPtr, DecorWindow> decors = new Dictionary<IntPtr, DecorWindow>();
        readonly HashSet<IntPtr> taskbarsAccented = new HashSet<IntPtr>();
        readonly uint selfPid = (uint)Process.GetCurrentProcess().Id;
        int tickCount;

        static readonly HashSet<string> SkipClasses = new HashSet<string>(new string[] {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
            "XamlExplorerHostIslandWindow", "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow",
            "MultitaskingViewFrame", "ForegroundStaging", "Shell_InputSwitchTopLevelWindow", "#32768", "tooltips_class32"
        });
        static readonly HashSet<string> StartProcs = new HashSet<string>(new string[] {
            "startmenuexperiencehost", "searchhost", "searchapp", "shellexperiencehost"
        });

        public Engine(Config c) { Cfg = c; }

        string ProcName(IntPtr h, out uint pid)
        {
            Native.GetWindowThreadProcessId(h, out pid);
            string n;
            if (procNames.TryGetValue(pid, out n)) return n;
            try { n = Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); }
            catch { n = ""; }
            procNames[pid] = n;
            return n;
        }
        public string ProcessOf(IntPtr h) { uint pid; return ProcName(h, out pid); }

        public static byte Pct(int pct) { return (byte)Math.Max(25, Math.Min(255, pct * 255 / 100)); }

        // ================================================================ ciclo principal
        public void Tick()
        {
            if (Paused) return;
            if (++tickCount % 100 == 0) procNames.Clear();

            IntPtr fg = Native.GetForegroundWindow();
            bool anyMax = false;
            List<IntPtr> wins = new List<IntPtr>();
            Native.EnumWindows(delegate (IntPtr h, IntPtr l) { if (Native.IsWindowVisible(h)) wins.Add(h); return true; }, IntPtr.Zero);

            foreach (IntPtr h in wins)
            {
                string cls = Native.ClassOf(h);
                if (SkipClasses.Contains(cls)) continue;
                uint pid;
                string proc = ProcName(h, out pid);
                if (pid == selfPid) continue;
                int style = Native.GetWindowLong(h, Native.GWL_STYLE);
                int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
                if ((style & Native.WS_CAPTION) != Native.WS_CAPTION || (ex & Native.WS_EX_TOOLWINDOW) != 0) continue;
                bool isExplorer = cls == "CabinetWClass";
                if (proc == "explorer" && !isExplorer) continue;

                bool iconic = Native.IsIconic(h);
                if (!iconic && Native.IsZoomed(h)) anyMax = true;
                bool full = Cfg.SkipFullscreen && IsFullscreen(h);
                if (full && !iconic) anyMax = true;
                bool excluded = isExplorer ? Cfg.Exclusions.Contains(proc) : !Cfg.Applies(proc);
                if (h == fg && proc.Length > 0) LastAppProc = proc;
                Zone z = isExplorer ? Cfg.Explorer : Cfg.Windows;

                // --- opacidad
                int pct = 100, ov, rule;
                if (full) pct = 100;
                else if (Overrides.TryGetValue(h, out ov)) pct = ov;
                else if (isExplorer) pct = z.Enabled ? z.Opacity : 100;
                else if (Cfg.Windows.Enabled && !excluded)
                {
                    if (Cfg.Rules.TryGetValue(proc, out rule)) pct = rule;
                    else pct = (h == fg) ? Cfg.Windows.Opacity : Cfg.InactiveOpacity;
                }
                SetAlpha(h, Pct(pct));

                // --- estilo DWM (Mica, esquinas, colores, modo oscuro)
                ApplyStyle(h, isExplorer, excluded || full);

                // --- fondo / borde grueso detras de la ventana
                bool ring = z.Border && z.BorderThick > 1;
                if ((z.HasBg || ring) && !full && !excluded)
                {
                    bool maxed = Native.IsZoomed(h);
                    int rad = (Config.IsWin11 && !maxed && Cfg.Corners != 1) ? (int)((Cfg.Corners == 3 ? 4 : 8) * Native.Scale(h)) : 0;
                    Decor(h, DecorKind.Window).Configure(z, ring && !maxed, rad, (ex & Native.WS_EX_TOPMOST) != 0);
                }
                else RemoveDecor(h);
            }

            ApplyStart();
            ApplyTaskbars(anyMax);
            Cleanup();
        }

        bool IsFullscreen(IntPtr h)
        {
            Native.RECT r;
            if (!Native.GetWindowRect(h, out r)) return false;
            Native.MONITORINFO mi = new Native.MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
            if (!Native.GetMonitorInfo(Native.MonitorFromWindow(h, 2), ref mi)) return false;
            return r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top &&
                   r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
        }

        // ================================================================ opacidad (ventana en capas)
        void SetAlpha(IntPtr h, byte a)
        {
            LayerState st;
            bool known = layers.TryGetValue(h, out st);
            int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            if (!known)
            {
                if (a == 255) return;
                st = new LayerState();
                // Si la app ya usa su propia capa (transparencia por pixel) no la tocamos
                st.Foreign = (ex & Native.WS_EX_LAYERED) != 0;
                layers[h] = st;
            }
            if (st.Foreign) return;
            if (a == 255) { RestoreLayer(h); layers.Remove(h); return; }
            bool force = false;
            if ((ex & Native.WS_EX_LAYERED) == 0) { Native.SetWindowLong(h, Native.GWL_EXSTYLE, ex | Native.WS_EX_LAYERED); force = true; }
            if (force || st.Alpha != a)
            {
                Native.SetLayeredWindowAttributes(h, 0, a, Native.LWA_ALPHA);
                st.Alpha = a;
            }
        }

        static void RestoreLayer(IntPtr h)
        {
            if (!Native.IsWindow(h)) return;
            Native.SetLayeredWindowAttributes(h, 0, 255, Native.LWA_ALPHA);
            int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            Native.SetWindowLong(h, Native.GWL_EXSTYLE, ex & ~Native.WS_EX_LAYERED);
        }

        public int CurrentPct(IntPtr h)
        {
            int v;
            if (Overrides.TryGetValue(h, out v)) return v;
            LayerState st;
            if (layers.TryGetValue(h, out st) && !st.Foreign) return (int)Math.Round(st.Alpha * 100.0 / 255);
            return 100;
        }

        // ================================================================ estilos DWM
        const int DEF = -1; // 0xFFFFFFFF = color por defecto

        void ApplyStyle(IntPtr h, bool isExplorer, bool off)
        {
            Zone z = isExplorer ? Cfg.Explorer : Cfg.Windows;
            int backdrop = off ? 0 : (isExplorer ? Cfg.ExplorerBackdrop : Cfg.Backdrop);
            bool extend = !off && Cfg.ExtendFrame && backdrop > 1;
            bool dark = !off && Cfg.DarkTitle;
            int corners = off ? 0 : Cfg.Corners;
            int border = (!off && z.Border) ? Native.ColorRef(z.BorderColor) : DEF;
            int caption = (!off && Cfg.CaptionEnabled) ? Native.ColorRef(Cfg.CaptionColor) : DEF;
            int text = (!off && Cfg.TitleTextEnabled) ? Native.ColorRef(Cfg.TitleTextColor) : DEF;
            string sig = backdrop + "|" + extend + "|" + dark + "|" + corners + "|" + border + "|" + caption + "|" + text;
            const string none = "0|False|False|0|-1|-1|-1";
            string cur;
            bool known = styled.TryGetValue(h, out cur);
            if (known ? cur == sig : sig == none) return;

            if (backdrop > 0 || known) Native.Dwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, backdrop);
            Native.MARGINS m = new Native.MARGINS();
            if (extend) { m.Left = m.Right = m.Top = m.Bottom = -1; }
            if (extend || (known && cur.Split('|')[1] == "True")) Native.DwmExtendFrameIntoClientArea(h, ref m);
            if (dark || (known && cur.Split('|')[2] == "True")) Native.Dwm(h, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, dark ? 1 : 0);
            Native.Dwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, corners);
            Native.Dwm(h, Native.DWMWA_BORDER_COLOR, border);
            Native.Dwm(h, Native.DWMWA_CAPTION_COLOR, caption);
            Native.Dwm(h, Native.DWMWA_TEXT_COLOR, text);
            if (sig == none) styled.Remove(h); else styled[h] = sig;
        }

        static void ResetStyle(IntPtr h, string sig)
        {
            if (!Native.IsWindow(h)) return;
            string[] p = sig.Split('|');
            if (p[0] != "0") Native.Dwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, 0);
            if (p[1] == "True") { Native.MARGINS m = new Native.MARGINS(); Native.DwmExtendFrameIntoClientArea(h, ref m); }
            if (p[2] == "True") Native.Dwm(h, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, 0);
            Native.Dwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 0);
            Native.Dwm(h, Native.DWMWA_BORDER_COLOR, DEF);
            Native.Dwm(h, Native.DWMWA_CAPTION_COLOR, DEF);
            Native.Dwm(h, Native.DWMWA_TEXT_COLOR, DEF);
        }

        // ================================================================ menu Inicio
        // Inicio y Busqueda viven en una "banda" especial que EnumWindows no devuelve; FindWindowEx si.
        void ApplyStart()
        {
            IntPtr h = IntPtr.Zero;
            while ((h = Native.FindWindowEx(IntPtr.Zero, h, "Windows.UI.Core.CoreWindow", null)) != IntPtr.Zero)
            {
                uint pid;
                string pn = ProcName(h, out pid);
                if (!StartProcs.Contains(pn)) continue;
                SetAlpha(h, Cfg.Start.Enabled ? Pct(Cfg.Start.Opacity) : (byte)255);
                if (pn == "startmenuexperiencehost")
                {
                    Zone z = Cfg.Start;
                    if (z.HasBg || z.Border)
                        Decor(h, DecorKind.Start).Configure(z, z.Border, (int)(8 * Native.Scale(h)), true);
                    else RemoveDecor(h);
                }
            }
        }

        // ================================================================ barra de tareas
        static List<IntPtr> Taskbars()
        {
            List<IntPtr> l = new List<IntPtr>();
            IntPtr main = Native.FindWindow("Shell_TrayWnd", null);
            if (main != IntPtr.Zero) l.Add(main);
            IntPtr sec = IntPtr.Zero;
            while ((sec = Native.FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) l.Add(sec);
            return l;
        }

        void ApplyTaskbars(bool maximized)
        {
            Zone z = Cfg.Taskbar;
            int op = z.Enabled ? z.Opacity : 100;
            if (maximized && Cfg.MaxEnabled) op = Cfg.MaxOpacity;
            foreach (IntPtr tb in Taskbars())
            {
                if (Cfg.TaskbarMode == 0) { if (taskbarsAccented.Remove(tb)) SetAccent(tb, 0, 0); }
                else { SetAccent(tb, Cfg.TaskbarMode, Cfg.TaskbarColor); taskbarsAccented.Add(tb); }
                SetAlpha(tb, Pct(op));

                if (z.HasBg || z.Border) Decor(tb, DecorKind.Taskbar).Configure(z, z.Border, 0, true);
                else RemoveDecor(tb);
            }
        }

        static void SetAccent(IntPtr h, int mode, uint argb)
        {
            uint a = (argb >> 24) & 0xFF, r = (argb >> 16) & 0xFF, g = (argb >> 8) & 0xFF, b = argb & 0xFF;
            Native.AccentPolicy p = new Native.AccentPolicy();
            switch (mode)
            {
                case 1: p.AccentState = 2; a = 0; break;
                case 2: p.AccentState = 3; break;
                case 3: p.AccentState = 4; if (a == 0) a = 1; break;
                case 4: p.AccentState = 1; break;
                default: p.AccentState = 0; break;
            }
            p.AccentFlags = 2;
            p.GradientColor = (a << 24) | (b << 16) | (g << 8) | r;
            int size = Marshal.SizeOf(p);
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(p, ptr, false);
                Native.WCAData d = new Native.WCAData();
                d.Attribute = 19; d.Data = ptr; d.SizeOfData = size;
                Native.SetWindowCompositionAttribute(h, ref d);
            }
            finally { Marshal.FreeHGlobal(ptr); }
        }

        // ================================================================ decoraciones
        DecorWindow Decor(IntPtr target, DecorKind kind)
        {
            DecorWindow d;
            if (!decors.TryGetValue(target, out d) || d.IsDisposed)
            {
                d = new DecorWindow(target, kind);
                decors[target] = d;
            }
            return d;
        }

        void RemoveDecor(IntPtr target)
        {
            DecorWindow d;
            if (decors.TryGetValue(target, out d)) { d.Close(); d.Dispose(); decors.Remove(target); }
        }

        /// Mantiene cada decoracion pegada detras de su ventana (se llama cada 30 ms).
        public void UpdateDecors()
        {
            if (decors.Count == 0) return;
            List<IntPtr> dead = null;
            foreach (KeyValuePair<IntPtr, DecorWindow> kv in decors)
            {
                if (!Native.IsWindow(kv.Key) || kv.Value.IsDisposed) { (dead = dead ?? new List<IntPtr>()).Add(kv.Key); continue; }
                try { kv.Value.Follow(); } catch { }
            }
            if (dead != null) foreach (IntPtr h in dead) RemoveDecor(h);
        }

        // ================================================================ limpieza
        void Cleanup()
        {
            List<IntPtr> dead = new List<IntPtr>();
            foreach (IntPtr h in layers.Keys) if (!Native.IsWindow(h)) dead.Add(h);
            foreach (IntPtr h in dead) layers.Remove(h);
            dead.Clear();
            foreach (IntPtr h in styled.Keys) if (!Native.IsWindow(h)) dead.Add(h);
            foreach (IntPtr h in dead) styled.Remove(h);
            dead.Clear();
            foreach (IntPtr h in Overrides.Keys) if (!Native.IsWindow(h)) dead.Add(h);
            foreach (IntPtr h in dead) Overrides.Remove(h);
            taskbarsAccented.RemoveWhere(delegate (IntPtr h) { return !Native.IsWindow(h); });
        }

        /// Devuelve todo a como estaba (al pausar o salir).
        public void RestoreAll()
        {
            foreach (KeyValuePair<IntPtr, LayerState> kv in layers) if (!kv.Value.Foreign) RestoreLayer(kv.Key);
            layers.Clear();
            foreach (KeyValuePair<IntPtr, string> kv in styled) ResetStyle(kv.Key, kv.Value);
            styled.Clear();
            foreach (IntPtr tb in Taskbars()) SetAccent(tb, 0, 0);
            taskbarsAccented.Clear();
            foreach (IntPtr h in new List<IntPtr>(decors.Keys)) RemoveDecor(h);
        }
    }
}
