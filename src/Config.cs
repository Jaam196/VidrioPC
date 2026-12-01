// VidrioPC - configuracion (config.ini) y ajustes del sistema de Windows
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VidrioPC
{
    /// Opciones comunes de cada zona: barra de tareas, menu Inicio, Explorador y ventanas.
    class Zone
    {
        public bool Enabled = true;          // transparencia activada
        public int Opacity = 85;             // % (en Ventanas: la ventana activa)
        public int Bg = 0;                   // 0 nada, 1 color, 2 imagen, 3 fondo de pantalla desenfocado
        public uint BgColor = 0x202020;      // RGB
        public string Image = "";
        public int Fit = 0;                  // 0 rellenar, 1 estirar, 2 centrar, 3 mosaico
        public int Blur = 50;                // 0-100 (fondo de pantalla)
        public uint Tint = 0x30000000;       // ARGB, capa de color encima de imagen/fondo
        public bool Border = false;
        public uint BorderColor = 0x0078D4;  // RGB
        public int BorderThick = 2;          // px

        public bool HasBg
        {
            get { return Bg == 1 || Bg == 3 || (Bg == 2 && Image.Length > 0 && File.Exists(Image)); }
        }

        public void Write(StringBuilder sb, string p)
        {
            sb.AppendLine(p + ".Enabled=" + Config.B(Enabled));
            sb.AppendLine(p + ".Opacity=" + Opacity);
            sb.AppendLine(p + ".Bg=" + Bg);
            sb.AppendLine(p + ".BgColor=" + BgColor.ToString("X6"));
            sb.AppendLine(p + ".Image=" + Image);
            sb.AppendLine(p + ".Fit=" + Fit);
            sb.AppendLine(p + ".Blur=" + Blur);
            sb.AppendLine(p + ".Tint=" + Tint.ToString("X8"));
            sb.AppendLine(p + ".Border=" + Config.B(Border));
            sb.AppendLine(p + ".BorderColor=" + BorderColor.ToString("X6"));
            sb.AppendLine(p + ".BorderThick=" + BorderThick);
        }

        public bool Read(string k, string v)
        {
            switch (k)
            {
                case "Enabled": Enabled = v == "1"; return true;
                case "Opacity": Opacity = Config.Int(v, Opacity, 10, 100); return true;
                case "Bg": Bg = Config.Int(v, Bg, 0, 3); return true;
                case "BgColor": BgColor = Config.Hex(v, BgColor) & 0xFFFFFF; return true;
                case "Image": Image = v; return true;
                case "Fit": Fit = Config.Int(v, Fit, 0, 3); return true;
                case "Blur": Blur = Config.Int(v, Blur, 0, 100); return true;
                case "Tint": Tint = Config.Hex(v, Tint); return true;
                case "Border": Border = v == "1"; return true;
                case "BorderColor": BorderColor = Config.Hex(v, BorderColor) & 0xFFFFFF; return true;
                case "BorderThick": BorderThick = Config.Int(v, BorderThick, 1, 12); return true;
            }
            return false;
        }
    }

    class Config
    {
        // Environment.OSVersion miente sin manifiesto (dice 6.2.9200), asi que leemos la build del registro
        public static readonly bool IsWin11 = GetBuild() >= 22000;
        static int GetBuild()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    return int.Parse((string)k.GetValue("CurrentBuildNumber"));
            }
            catch { return 0; }
        }

        public Zone Taskbar = new Zone(), Start = new Zone(), Explorer = new Zone(), Windows = new Zone();

        // Barra de tareas
        public int TaskbarMode = IsWin11 ? 0 : 1;   // efecto de fondo de Windows 10: 0 normal, 1 transparente, 2 blur, 3 acrilico, 4 color
        public uint TaskbarColor = 0x40000000;      // ARGB para ese efecto
        public bool MaxEnabled = false;             // otra opacidad con una ventana maximizada
        public int MaxOpacity = 100;

        // Ventanas
        public int InactiveOpacity = 85;
        public bool SkipFullscreen = true;
        public List<string> Exclusions = new List<string>(new string[] { "mstsc", "vmconnect" });
        public int WindowsMode = 0;                  // 0 todos menos los excluidos, 1 solo los de la lista
        public List<string> Inclusions = new List<string>();

        /// ¿Se aplica VidrioPC a las ventanas de este programa? (el Explorador tiene su propia opcion)
        public bool Applies(string proc)
        {
            if (Exclusions.Contains(proc)) return false;
            return WindowsMode == 0 || Inclusions.Contains(proc) || Rules.ContainsKey(proc);
        }
        public Dictionary<string, int> Rules = new Dictionary<string, int>();

        // Estilo de ventanas (estilo Mica For Everyone / Windhawk)
        public int Backdrop = 0;          // 0 no cambiar, 1 ninguno, 2 Mica, 3 Acrilico, 4 Mica alternativo
        public int ExplorerBackdrop = 0;
        public bool ExtendFrame = false;  // Mica/Acrilico en toda la ventana
        public bool DarkTitle = false;
        public int Corners = 0;           // 0 por defecto, 1 cuadradas, 2 redondeadas, 3 redondeadas pequenas
        public bool CaptionEnabled = false; public uint CaptionColor = 0x202020;
        public bool TitleTextEnabled = false; public uint TitleTextColor = 0xFFFFFF;

        // General
        public bool Hotkeys = true;
        public int Interval = 400;

        public Config()
        {
            Taskbar.Opacity = IsWin11 ? 60 : 100;
            Start.Opacity = 80;
            Explorer.Opacity = 85;
            Windows.Opacity = 100;
        }

        public Dictionary<string, Zone> Zones()
        {
            Dictionary<string, Zone> d = new Dictionary<string, Zone>();
            d["Taskbar"] = Taskbar; d["Start"] = Start; d["Explorer"] = Explorer; d["Windows"] = Windows;
            return d;
        }

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VidrioPC"); }
        }
        public static string FilePath { get { return Path.Combine(Dir, "config.ini"); } }

        public static Config Load()
        {
            Config c = new Config();
            try
            {
                if (!File.Exists(FilePath)) return c;
                foreach (string raw in File.ReadAllLines(FilePath))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    int eq = line.IndexOf('=');
                    if (eq < 0) continue;
                    c.Set(line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim());
                }
            }
            catch { }
            return c;
        }

        void Set(string k, string v)
        {
            int dot = k.IndexOf('.');
            if (dot > 0)
            {
                Zone z;
                if (Zones().TryGetValue(k.Substring(0, dot), out z)) z.Read(k.Substring(dot + 1), v);
                return;
            }
            switch (k)
            {
                case "TaskbarMode": TaskbarMode = Int(v, TaskbarMode, 0, 4); break;
                case "TaskbarColor": TaskbarColor = Hex(v, TaskbarColor); break;
                case "MaxEnabled": MaxEnabled = v == "1"; break;
                case "MaxOpacity": MaxOpacity = Int(v, MaxOpacity, 10, 100); break;
                case "InactiveOpacity": InactiveOpacity = Int(v, InactiveOpacity, 10, 100); break;
                case "SkipFullscreen": SkipFullscreen = v == "1"; break;
                case "Exclusions": Exclusions = ParseList(v); break;
                case "WindowsMode": WindowsMode = Int(v, WindowsMode, 0, 1); break;
                case "Inclusions": Inclusions = ParseList(v); break;
                case "Rules": Rules = ParseRules(v); break;
                case "Backdrop": Backdrop = Int(v, Backdrop, 0, 4); break;
                case "ExplorerBackdrop": ExplorerBackdrop = Int(v, ExplorerBackdrop, 0, 4); break;
                case "ExtendFrame": ExtendFrame = v == "1"; break;
                case "DarkTitle": DarkTitle = v == "1"; break;
                case "Corners": Corners = Int(v, Corners, 0, 3); break;
                case "CaptionEnabled": CaptionEnabled = v == "1"; break;
                case "CaptionColor": CaptionColor = Hex(v, CaptionColor) & 0xFFFFFF; break;
                case "TitleTextEnabled": TitleTextEnabled = v == "1"; break;
                case "TitleTextColor": TitleTextColor = Hex(v, TitleTextColor) & 0xFFFFFF; break;
                case "Hotkeys": Hotkeys = v == "1"; break;
                case "Interval": Interval = Int(v, Interval, 100, 5000); break;

                // ---- claves de versiones anteriores (se convierten al formato nuevo)
                case "TaskbarOpacity": Taskbar.Opacity = Int(v, 60, 10, 100); break;
                case "WindowsEnabled": Windows.Enabled = v == "1"; break;
                case "ActiveOpacity": Windows.Opacity = Int(v, 100, 10, 100); break;
                case "StartEnabled": Start.Enabled = v == "1"; break;
                case "StartOpacity": Start.Opacity = Int(v, 80, 10, 100); break;
                case "ExplorerEnabled": Explorer.Enabled = v == "1"; break;
                case "ExplorerOpacity": Explorer.Opacity = Int(v, 85, 10, 100); break;
                case "BorderEnabled": Windows.Border = Explorer.Border = v == "1"; break;
                case "BorderColor": Windows.BorderColor = Explorer.BorderColor = Hex(v, 0x0078D4) & 0xFFFFFF; break;
                case "TaskbarBorderEnabled": Taskbar.Border = v == "1"; break;
                case "TaskbarBorderColor": Taskbar.BorderColor = Hex(v, 0x0078D4) & 0xFFFFFF; break;
                case "StartBorderEnabled": Start.Border = v == "1"; break;
                case "StartBorderColor": Start.BorderColor = Hex(v, 0x0078D4) & 0xFFFFFF; break;
                case "BorderThickness": Taskbar.BorderThick = Start.BorderThick = Int(v, 2, 1, 12); break;
                default:
                    foreach (KeyValuePair<string, Zone> kv in Zones())
                    {
                        if (k == kv.Key + "BgEnabled") { if (v == "1" && kv.Value.Bg == 0) kv.Value.Bg = 2; if (v != "1") kv.Value.Bg = 0; }
                        else if (k == kv.Key + "BgPath") kv.Value.Image = v;
                        else if (k == kv.Key + "BgFit") kv.Value.Fit = Int(v, 0, 0, 3);
                    }
                    break;
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(Dir);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Configuracion de VidrioPC (mejor cambiarla desde la ventana de ajustes)");
            foreach (KeyValuePair<string, Zone> kv in Zones()) kv.Value.Write(sb, kv.Key);
            sb.AppendLine("TaskbarMode=" + TaskbarMode);
            sb.AppendLine("TaskbarColor=" + TaskbarColor.ToString("X8"));
            sb.AppendLine("MaxEnabled=" + B(MaxEnabled));
            sb.AppendLine("MaxOpacity=" + MaxOpacity);
            sb.AppendLine("InactiveOpacity=" + InactiveOpacity);
            sb.AppendLine("SkipFullscreen=" + B(SkipFullscreen));
            sb.AppendLine("Exclusions=" + string.Join(";", Exclusions.ToArray()));
            sb.AppendLine("WindowsMode=" + WindowsMode);
            sb.AppendLine("Inclusions=" + string.Join(";", Inclusions.ToArray()));
            List<string> r = new List<string>();
            foreach (KeyValuePair<string, int> kv in Rules) r.Add(kv.Key + ":" + kv.Value);
            sb.AppendLine("Rules=" + string.Join(";", r.ToArray()));
            sb.AppendLine("Backdrop=" + Backdrop);
            sb.AppendLine("ExplorerBackdrop=" + ExplorerBackdrop);
            sb.AppendLine("ExtendFrame=" + B(ExtendFrame));
            sb.AppendLine("DarkTitle=" + B(DarkTitle));
            sb.AppendLine("Corners=" + Corners);
            sb.AppendLine("CaptionEnabled=" + B(CaptionEnabled));
            sb.AppendLine("CaptionColor=" + CaptionColor.ToString("X6"));
            sb.AppendLine("TitleTextEnabled=" + B(TitleTextEnabled));
            sb.AppendLine("TitleTextColor=" + TitleTextColor.ToString("X6"));
            sb.AppendLine("Hotkeys=" + B(Hotkeys));
            sb.AppendLine("Interval=" + Interval);
            File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
        }

        public static string B(bool b) { return b ? "1" : "0"; }
        public static int Int(string s, int def, int min, int max)
        {
            int v; if (!int.TryParse(s, out v)) return def;
            return Math.Max(min, Math.Min(max, v));
        }
        public static uint Hex(string s, uint def)
        {
            uint v; return uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) ? v : def;
        }
        public static string NormProc(string s)
        {
            s = s.Trim().ToLowerInvariant();
            if (s.EndsWith(".exe")) s = s.Substring(0, s.Length - 4);
            return s;
        }
        public static List<string> ParseList(string v)
        {
            List<string> l = new List<string>();
            foreach (string p in v.Split(new char[] { ';', ',', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string n = NormProc(p);
                if (n.Length > 0 && !l.Contains(n)) l.Add(n);
            }
            return l;
        }
        public static Dictionary<string, int> ParseRules(string v)
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            foreach (string p in v.Split(new char[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int i = p.LastIndexOfAny(new char[] { ':', '=' });
                if (i <= 0) continue;
                string n = NormProc(p.Substring(0, i));
                int pct;
                if (n.Length > 0 && int.TryParse(p.Substring(i + 1).Trim().TrimEnd('%'), out pct))
                    d[n] = Math.Max(10, Math.Min(100, pct));
            }
            return d;
        }

        // ---- Inicio con Windows
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool Autostart
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue("VidrioPC") != null;
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue("VidrioPC", "\"" + Application.ExecutablePath + "\" --tray");
                    else if (k.GetValue("VidrioPC") != null) k.DeleteValue("VidrioPC");
                }
            }
        }
    }

    /// Ajustes propios de Windows (los mismos que en Configuracion > Personalizacion), leidos y escritos en el registro.
    static class SysSettings
    {
        const string Pers = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        const string DwmKey = @"Software\Microsoft\Windows\DWM";
        const string AccentKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        const string SearchKey = @"Software\Microsoft\Windows\CurrentVersion\Search";

        static int Get(string key, string name, int def)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key))
                {
                    object o = k == null ? null : k.GetValue(name);
                    return o == null ? def : unchecked((int)Convert.ToInt64(o));
                }
            }
            catch { return def; }
        }
        static void Set(string key, string name, int v)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key))
                k.SetValue(name, v, RegistryValueKind.DWord);
        }

        public static bool AppsDark
        {
            get { return Get(Pers, "AppsUseLightTheme", 1) == 0; }
            set { Set(Pers, "AppsUseLightTheme", value ? 0 : 1); Native.Broadcast("ImmersiveColorSet"); }
        }
        public static bool SystemDark
        {
            get { return Get(Pers, "SystemUsesLightTheme", 0) == 0; }
            set { Set(Pers, "SystemUsesLightTheme", value ? 0 : 1); Native.Broadcast("ImmersiveColorSet"); }
        }
        public static bool Transparency
        {
            get { return Get(Pers, "EnableTransparency", 1) != 0; }
            set { Set(Pers, "EnableTransparency", value ? 1 : 0); Native.Broadcast("ImmersiveColorSet"); }
        }
        public static bool AccentOnTaskbar
        {
            get { return Get(Pers, "ColorPrevalence", 0) != 0; }
            set { Set(Pers, "ColorPrevalence", value ? 1 : 0); Native.Broadcast("ImmersiveColorSet"); }
        }
        public static bool AccentOnTitleBars
        {
            get { return Get(DwmKey, "ColorPrevalence", 0) != 0; }
            set { Set(DwmKey, "ColorPrevalence", value ? 1 : 0); Native.Broadcast("ImmersiveColorSet"); }
        }
        public static bool TaskbarLeft
        {
            get { return Get(Adv, "TaskbarAl", 1) == 0; }
            set { Set(Adv, "TaskbarAl", value ? 0 : 1); Native.Broadcast("TraySettings"); }
        }
        public static bool ClockSeconds
        {
            get { return Get(Adv, "ShowSecondsInSystemClock", 0) != 0; }
            set { Set(Adv, "ShowSecondsInSystemClock", value ? 1 : 0); Native.Broadcast("TraySettings"); }
        }
        public static bool TaskView
        {
            get { return Get(Adv, "ShowTaskViewButton", 1) != 0; }
            set { Set(Adv, "ShowTaskViewButton", value ? 1 : 0); Native.Broadcast("TraySettings"); }
        }
        /// 0 oculto, 1 icono, 2 cuadro de busqueda, 3 icono y etiqueta
        public static int SearchMode
        {
            get { return Math.Max(0, Math.Min(3, Get(SearchKey, "SearchboxTaskbarMode", 2))); }
            set { Set(SearchKey, "SearchboxTaskbarMode", value); Native.Broadcast("TraySettings"); }
        }

        public static bool AutoHide
        {
            get
            {
                Native.APPBARDATA d = new Native.APPBARDATA();
                d.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(d);
                return ((long)Native.SHAppBarMessage(4, ref d) & 1) != 0;   // ABM_GETSTATE
            }
            set
            {
                Native.APPBARDATA d = new Native.APPBARDATA();
                d.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(d);
                d.hWnd = Native.FindWindow("Shell_TrayWnd", null);
                d.lParam = new IntPtr(value ? 1 : 2);                       // ABS_AUTOHIDE / ABS_ALWAYSONTOP
                Native.SHAppBarMessage(10, ref d);                           // ABM_SETSTATE
            }
        }

        /// Color de acento de Windows (RGB 0xRRGGBB)
        public static uint Accent
        {
            get
            {
                int abgr = Get(DwmKey, "AccentColor", unchecked((int)0xFFD77800));
                uint u = unchecked((uint)abgr);
                return ((u & 0xFF) << 16) | (u & 0xFF00) | ((u >> 16) & 0xFF);
            }
            set
            {
                uint r = (value >> 16) & 0xFF, g = (value >> 8) & 0xFF, b = value & 0xFF;
                int abgr = unchecked((int)(0xFF000000 | (b << 16) | (g << 8) | r));
                int argb = unchecked((int)(0xC4000000 | (r << 16) | (g << 8) | b));
                Set(DwmKey, "AccentColor", abgr);
                Set(DwmKey, "ColorizationColor", argb);
                Set(DwmKey, "ColorizationAfterglow", argb);
                Set(AccentKey, "AccentColorMenu", abgr);
                uint dr = r * 7 / 10, dg = g * 7 / 10, db = b * 7 / 10;
                Set(AccentKey, "StartColorMenu", unchecked((int)(0xFF000000 | (db << 16) | (dg << 8) | dr)));
                // Paleta de 8 tonos (de mas claro a mas oscuro), formato R,G,B,0
                double[] f = { 1.6, 1.4, 1.2, 1.0, 0.8, 0.6, 0.4, 0.3 };
                byte[] pal = new byte[32];
                for (int i = 0; i < 8; i++)
                {
                    pal[i * 4] = Shade(r, f[i]); pal[i * 4 + 1] = Shade(g, f[i]); pal[i * 4 + 2] = Shade(b, f[i]); pal[i * 4 + 3] = 0;
                }
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(AccentKey))
                    k.SetValue("AccentPalette", pal, RegistryValueKind.Binary);
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop"))
                    k.SetValue("AutoColorization", "0");
                Native.Broadcast("ImmersiveColorSet");
            }
        }
        static byte Shade(uint c, double f)
        {
            double v = f >= 1 ? c + (255 - c) * (f - 1) : c * f;
            return (byte)Math.Max(0, Math.Min(255, (int)v));
        }

        public static void RestartExplorer()
        {
            foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName("explorer"))
                try { p.Kill(); } catch { }
            System.Threading.Thread.Sleep(1500);
            if (System.Diagnostics.Process.GetProcessesByName("explorer").Length == 0)
                System.Diagnostics.Process.Start("explorer.exe");
        }
    }
}
