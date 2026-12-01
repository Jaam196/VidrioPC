// VidrioPC - icono de la bandeja, atajos de teclado y arranque
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("VidrioPC")]
[assembly: System.Reflection.AssemblyProduct("VidrioPC")]
[assembly: System.Reflection.AssemblyVersion("2.2.0.0")]

namespace VidrioPC
{
    class HotkeyWindow : NativeWindow, IDisposable
    {
        public event Action<int> Pressed;
        public const int OpUp = 1, OpDown = 2, OpReset = 3, OpSave = 4, OpToggle = 5;
        const uint MOD_ALT = 1, MOD_CTRL = 2, MOD_NOREPEAT = 0x4000;

        public HotkeyWindow() { CreateHandle(new CreateParams()); }

        /// Registra los atajos y devuelve los que ya usa otro programa.
        public List<string> RegisterAll()
        {
            UnregisterAll();
            uint m = MOD_CTRL | MOD_ALT | MOD_NOREPEAT;
            List<string> failed = new List<string>();
            if (!Native.RegisterHotKey(Handle, OpUp, MOD_CTRL | MOD_ALT, 0x26)) failed.Add("Ctrl+Alt+↑");
            if (!Native.RegisterHotKey(Handle, OpDown, MOD_CTRL | MOD_ALT, 0x28)) failed.Add("Ctrl+Alt+↓");
            if (!Native.RegisterHotKey(Handle, OpReset, m, 0x30)) failed.Add("Ctrl+Alt+0");
            if (!Native.RegisterHotKey(Handle, OpSave, m, 0x53)) failed.Add("Ctrl+Alt+S");
            if (!Native.RegisterHotKey(Handle, OpToggle, m, 0x50)) failed.Add("Ctrl+Alt+P");
            return failed;
        }
        public void UnregisterAll() { for (int i = 1; i <= 5; i++) Native.UnregisterHotKey(Handle, i); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && Pressed != null) Pressed(m.WParam.ToInt32());
            base.WndProc(ref m);
        }
        public void Dispose() { UnregisterAll(); DestroyHandle(); }
    }

    class TrayApp : ApplicationContext
    {
        public const string ShowEventName = "VidrioPC_ShowSettings";
        Config cfg;
        readonly Engine engine;
        readonly NotifyIcon tray;
        readonly System.Windows.Forms.Timer timer, decorTimer;
        readonly HotkeyWindow hotkeys;
        readonly ToolStripMenuItem pauseItem;
        readonly EventWaitHandle showEvent;
        SettingsForm settings;

        public TrayApp(bool showSettings)
        {
            cfg = Config.Load();
            if (!File.Exists(Config.FilePath))
            {
                try { cfg.Save(); Config.Autostart = true; } catch { }   // primera vez: arrancar con Windows
            }
            else { try { cfg.Save(); } catch { } }                       // reescribe el formato nuevo
            engine = new Engine(cfg);

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Ajustes…", null, delegate { ShowSettings(); });
            pauseItem = new ToolStripMenuItem("Pausar", null, delegate { TogglePause(); });
            menu.Items.Add(pauseItem);
            menu.Items.Add(new ToolStripSeparator());
            // Añadir / quitar de un clic el ultimo programa que se uso
            ToolStripMenuItem includeItem = new ToolStripMenuItem("", null, delegate { SetAppRule(engine.LastAppProc, true); });
            ToolStripMenuItem excludeItem = new ToolStripMenuItem("", null, delegate { SetAppRule(engine.LastAppProc, false); });
            menu.Items.Add(includeItem);
            menu.Items.Add(excludeItem);
            ToolStripSeparator appSep = new ToolStripSeparator();
            menu.Items.Add(appSep);
            menu.Opening += delegate
            {
                string p = engine.LastAppProc;
                bool has = p.Length > 0;
                includeItem.Visible = excludeItem.Visible = appSep.Visible = has;
                if (!has) return;
                bool on = cfg.Applies(p);
                includeItem.Text = "Hacer transparente «" + p + "»";
                excludeItem.Text = "No tocar «" + p + "»";
                includeItem.Checked = on;
                excludeItem.Checked = !on;
            };
            menu.Items.Add("Salir", null, delegate { Quit(); });

            tray = new NotifyIcon();
            tray.Icon = MakeIcon();
            tray.Text = "VidrioPC";
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.DoubleClick += delegate { ShowSettings(); };

            // Si se abre VidrioPC otra vez (acceso directo), la otra copia nos avisa y abrimos los ajustes
            SynchronizationContext ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            ThreadPool.RegisterWaitForSingleObject(showEvent,
                delegate { ui.Post(delegate { ShowSettings(); }, null); }, null, -1, false);

            hotkeys = new HotkeyWindow();
            hotkeys.Pressed += OnHotkey;
            ApplyHotkeys();

            timer = new System.Windows.Forms.Timer();
            timer.Interval = cfg.Interval;
            timer.Tick += delegate { Step(); };
            timer.Start();
            Step();

            // Temporizador rapido: mantiene los fondos/bordes pegados a su ventana al moverla
            decorTimer = new System.Windows.Forms.Timer();
            decorTimer.Interval = 30;
            decorTimer.Tick += delegate { if (!engine.Paused) try { engine.UpdateDecors(); } catch { } };
            decorTimer.Start();

            SystemEvents.SessionEnding += delegate { try { engine.RestoreAll(); } catch { } };
            if (showSettings) ShowSettings();
        }

        void Step()
        {
            try { Gfx.CheckWallpaper(); engine.Tick(); } catch { }
        }

        void ApplyHotkeys()
        {
            if (cfg.Hotkeys)
            {
                List<string> failed = hotkeys.RegisterAll();
                if (failed.Count > 0)
                    tray.ShowBalloonTip(4000, "VidrioPC", "Estos atajos ya los usa otro programa: " +
                        string.Join(", ", failed.ToArray()), ToolTipIcon.Warning);
            }
            else hotkeys.UnregisterAll();
        }

        void OnChanged()
        {
            timer.Interval = cfg.Interval;
            engine.Cfg = cfg;
            Step();
        }

        void ShowSettings()
        {
            if (settings != null && !settings.IsDisposed) { settings.Activate(); return; }
            bool hk = cfg.Hotkeys;
            settings = new SettingsForm(cfg, OnChanged,
                delegate
                {
                    try { cfg.Save(); } catch (Exception e) { MessageBox.Show(e.Message, "VidrioPC"); }
                    if (hk != cfg.Hotkeys) ApplyHotkeys();
                },
                delegate
                {
                    engine.RestoreAll();
                    cfg = Config.Load(); engine.Cfg = cfg; OnChanged();
                });
            SettingsForm current = settings;
            current.Reopen += delegate { current.SaveAndClose(); ShowSettings(); };
            settings.Show();
            settings.Activate();
        }

        /// Incluye o excluye un programa desde el menu del icono y guarda.
        void SetAppRule(string proc, bool include)
        {
            if (proc.Length == 0) return;
            if (include)
            {
                cfg.Exclusions.Remove(proc);
                if (cfg.WindowsMode == 1 && !cfg.Inclusions.Contains(proc)) cfg.Inclusions.Add(proc);
            }
            else
            {
                cfg.Inclusions.Remove(proc);
                cfg.Rules.Remove(proc);
                if (!cfg.Exclusions.Contains(proc)) cfg.Exclusions.Add(proc);
            }
            try { cfg.Save(); } catch { }
            Step();
            tray.ShowBalloonTip(2000, "VidrioPC", include ? "Ahora se aplica a «" + proc + "»" : "Ya no se toca «" + proc + "»", ToolTipIcon.Info);
            // Si la ventana de ajustes esta abierta, se reabre para mostrar las listas al dia
            if (settings != null && !settings.IsDisposed) { settings.SaveAndClose(); ShowSettings(); }
        }

        void TogglePause()
        {
            engine.Paused = !engine.Paused;
            if (engine.Paused) engine.RestoreAll();
            pauseItem.Checked = engine.Paused;
            tray.Text = engine.Paused ? "VidrioPC (en pausa)" : "VidrioPC";
            if (!engine.Paused) Step();
        }

        void OnHotkey(int id)
        {
            IntPtr fg = Native.GetForegroundWindow();
            switch (id)
            {
                case HotkeyWindow.OpUp:
                case HotkeyWindow.OpDown:
                    if (fg == IntPtr.Zero) return;
                    int cur = engine.CurrentPct(fg);
                    engine.Overrides[fg] = Math.Max(20, Math.Min(100, cur + (id == HotkeyWindow.OpUp ? 10 : -10)));
                    engine.Tick();
                    break;
                case HotkeyWindow.OpReset:
                    engine.Overrides[fg] = 100;
                    engine.Tick();
                    engine.Overrides.Remove(fg);
                    break;
                case HotkeyWindow.OpSave:
                    string proc = engine.ProcessOf(fg);
                    if (proc.Length == 0) return;
                    int pct = engine.CurrentPct(fg);
                    cfg.Rules[proc] = pct;
                    try { cfg.Save(); } catch { }
                    tray.ShowBalloonTip(2000, "VidrioPC", "Guardado: " + proc + " al " + pct + " %", ToolTipIcon.Info);
                    break;
                case HotkeyWindow.OpToggle:
                    TogglePause();
                    break;
            }
        }

        void Quit()
        {
            timer.Stop();
            decorTimer.Stop();
            try { engine.RestoreAll(); } catch { }
            hotkeys.Dispose();
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }

        public static Icon MakeIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (GraphicsPath path = Gfx.Rounded(new Rectangle(2, 2, 27, 27), 7))
                    {
                        using (LinearGradientBrush br = new LinearGradientBrush(new Rectangle(2, 2, 28, 28),
                            Color.FromArgb(200, 90, 170, 255), Color.FromArgb(140, 160, 110, 255), 45f))
                            g.FillPath(br, path);
                        using (Pen pen = new Pen(Color.FromArgb(230, 255, 255, 255), 2f)) g.DrawPath(pen, path);
                    }
                    using (Pen shine = new Pen(Color.FromArgb(200, 255, 255, 255), 2.5f)) g.DrawLine(shine, 9, 21, 20, 10);
                    using (Pen shine2 = new Pen(Color.FromArgb(130, 255, 255, 255), 2f)) g.DrawLine(shine2, 15, 23, 23, 15);
                }
                IntPtr h = bmp.GetHicon();
                Icon ic = (Icon)Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return ic;
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool created;
            using (Mutex m = new Mutex(true, "VidrioPC_SingleInstance", out created))
            {
                if (!created)
                {
                    // Ya esta en marcha: le pedimos que abra sus ajustes (salvo al arrancar con Windows)
                    if (Array.IndexOf(args, "--tray") < 0)
                    {
                        try { using (EventWaitHandle ev = EventWaitHandle.OpenExisting(TrayApp.ShowEventName)) ev.Set(); }
                        catch { MessageBox.Show("VidrioPC ya se está ejecutando. Búscalo en la bandeja del sistema (junto al reloj).", "VidrioPC"); }
                    }
                    return;
                }
                try { Native.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp(Array.IndexOf(args, "--tray") < 0));
            }
        }
    }
}
