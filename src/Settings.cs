// VidrioPC - ventana de ajustes con menu lateral
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace VidrioPC
{
    class SettingsForm : Form
    {
        readonly Config cfg;
        readonly Action onChange, onSave, onCancel;
        bool saved, cancelled;
        public event Action Reopen;

        static readonly string[] Modes = { "Normal (sin cambios)", "Transparente", "Desenfoque (blur)", "Acrílico", "Color sólido" };
        static readonly string[] Backdrops = { "No cambiar", "Ninguno", "Mica", "Acrílico", "Mica alternativo (Tabbed)" };
        static readonly string[] CornerNames = { "Por defecto", "Cuadradas", "Redondeadas", "Redondeadas pequeñas" };
        static readonly string[] Sections = { "Barra de tareas", "Menú Inicio", "Explorador", "Ventanas", "Fondos de imagen", "Estilo de ventanas", "Sistema (Windows)", "General" };

        readonly ListBox nav = new ListBox();
        readonly List<Panel> pages = new List<Panel>();
        static int lastPage;

        public SettingsForm(Config c, Action changed, Action saveAction, Action cancelAction)
        {
            cfg = c; onChange = changed; onSave = saveAction; onCancel = cancelAction;
            Text = "VidrioPC - Ajustes";
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.None;   // escalamos a mano segun los DPI (final del constructor)
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            ClientSize = new Size(800, 580);
            Icon = TrayApp.MakeIcon();

            nav.SetBounds(10, 10, 190, 515);
            nav.DrawMode = DrawMode.OwnerDrawFixed;
            nav.IntegralHeight = false;
            nav.BorderStyle = BorderStyle.None;
            nav.BackColor = Color.FromArgb(243, 243, 243);
            nav.Items.AddRange(Sections);
            nav.DrawItem += DrawNav;
            Controls.Add(nav);

            Panel host = new Panel(); host.SetBounds(210, 10, 580, 515); host.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(host);
            Panel[] built = { BuildTaskbar(), BuildStart(), BuildExplorer(), BuildWindows(), BuildBackgrounds(), BuildStyle(), BuildSystem(), BuildGeneral() };
            foreach (Panel p in built)
            {
                p.Dock = DockStyle.Fill; p.AutoScroll = true; p.Visible = false;
                host.Controls.Add(p); pages.Add(p);
            }
            nav.SelectedIndexChanged += delegate
            {
                for (int i = 0; i < pages.Count; i++) pages[i].Visible = i == nav.SelectedIndex;
                lastPage = nav.SelectedIndex;
            };
            nav.SelectedIndex = Math.Min(lastPage, Sections.Length - 1);

            Button save = new Button(); save.Text = "Guardar"; save.SetBounds(540, 538, 120, 32);
            save.Click += delegate { saved = true; onSave(); Close(); };
            Button cancel = new Button(); cancel.Text = "Cancelar"; cancel.SetBounds(670, 538, 120, 32);
            cancel.Click += delegate { cancelled = true; onCancel(); Close(); };
            Controls.Add(save); Controls.Add(cancel);
            AcceptButton = save; CancelButton = cancel;
            // Cerrar con la X = Cancelar (deshace los cambios no guardados)
            FormClosing += delegate { if (!saved && !cancelled) { cancelled = true; onCancel(); } };

            // Las posiciones estan pensadas para 96 DPI; las fuentes ya crecen solas, asi que escalamos el resto.
            float f;
            using (Graphics g = CreateGraphics()) f = g.DpiX / 96f;
            if (Math.Abs(f - 1f) > 0.01f) Scale(new SizeF(f, f));
            nav.ItemHeight = (int)(38 * f);
            StartPosition = FormStartPosition.Manual;
            Load += delegate
            {
                Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
                if (Height > wa.Height) Height = wa.Height;
                if (Width > wa.Width) Width = wa.Width;
                Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            };
        }

        public void SaveAndClose() { saved = true; onSave(); Close(); }

        void DrawNav(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush bg = new SolidBrush(sel ? Color.FromArgb(0, 103, 192) : nav.BackColor)) e.Graphics.FillRectangle(bg, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Sections[e.Index], new Font(Font.FontFamily, 10.5f, sel ? FontStyle.Bold : FontStyle.Regular),
                Rectangle.Inflate(e.Bounds, -10, 0), sel ? Color.White : Color.FromArgb(30, 30, 30),
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        // ================================================================ helpers de maquetacion
        static Panel Page() { Panel p = new Panel(); return p; }
        static Label Lbl(Control p, string t, int x, int y, int w)
        {
            Label l = new Label(); l.Text = t; l.SetBounds(x, y, w, 22); l.AutoSize = false; p.Controls.Add(l); return l;
        }
        void Header(Control p, string t, ref int y)
        {
            y += 4;
            Label l = Lbl(p, t, 16, y, 520); l.Font = new Font(Font.FontFamily, 11f, FontStyle.Bold); l.Height = 26;
            y += 32;
        }
        static Label Note(Control p, string t, ref int y, int h)
        {
            Label l = new Label(); l.Text = t; l.SetBounds(16, y, 520, h); l.ForeColor = SystemColors.GrayText; p.Controls.Add(l);
            y += h + 6; return l;
        }
        TrackBar Slider(Control p, string t, int min, int max, int val, ref int y, Action<int> set) { return Slider(p, t, min, max, val, ref y, set, " %"); }
        TrackBar Slider(Control p, string t, int min, int max, int val, ref int y, Action<int> set, string unit)
        {
            Label title = Lbl(p, t, 16, y + 6, 210);
            TrackBar tb = new TrackBar();
            tb.Minimum = min; tb.Maximum = max; tb.Value = Math.Max(min, Math.Min(max, val));
            tb.TickFrequency = Math.Max(1, (max - min) / 10); tb.SmallChange = 1; tb.LargeChange = Math.Max(1, (max - min) / 10);
            tb.SetBounds(228, y, 250, 40);
            Label v = Lbl(p, tb.Value + unit, 484, y + 6, 60);
            tb.ValueChanged += delegate { v.Text = tb.Value + unit; set(tb.Value); onChange(); };
            tb.EnabledChanged += delegate { v.Enabled = tb.Enabled; title.Enabled = tb.Enabled; };
            p.Controls.Add(tb);
            y += 46;
            return tb;
        }
        ComboBox Combo(Control p, string t, string[] items, int sel, ref int y, Action<int> set)
        {
            Lbl(p, t, 16, y + 4, 210);
            ComboBox cb = new ComboBox(); cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.Items.AddRange(items); cb.SelectedIndex = Math.Max(0, Math.Min(items.Length - 1, sel)); cb.SetBounds(228, y, 300, 26);
            cb.SelectedIndexChanged += delegate { set(cb.SelectedIndex); onChange(); };
            p.Controls.Add(cb);
            y += 38;
            return cb;
        }
        CheckBox Check(Control p, string t, bool val, ref int y, Action<bool> set)
        {
            CheckBox c = new CheckBox(); c.Text = t; c.Checked = val; c.SetBounds(16, y, 520, 26);
            c.CheckedChanged += delegate { set(c.Checked); onChange(); };
            p.Controls.Add(c);
            y += 34;
            return c;
        }
        /// Muestra de color + boton. Devuelve los controles para poder activarlos/desactivarlos.
        Control[] ColorPick(Control p, string t, uint rgb, ref int y, Action<uint> set)
        {
            Label l = Lbl(p, t, 16, y + 6, 210);
            Panel sw = new Panel(); sw.SetBounds(228, y + 2, 40, 26); sw.BorderStyle = BorderStyle.FixedSingle;
            sw.BackColor = Color.FromArgb((int)(0xFF000000 | rgb));
            Button b = new Button(); b.Text = "Elegir color…"; b.SetBounds(276, y, 140, 30);
            b.Click += delegate
            {
                using (ColorDialog d = new ColorDialog())
                {
                    d.FullOpen = true; d.Color = sw.BackColor;
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        sw.BackColor = d.Color;
                        set((uint)d.Color.ToArgb() & 0xFFFFFF);
                        onChange();
                    }
                }
            };
            p.Controls.Add(sw); p.Controls.Add(b);
            y += 40;
            return new Control[] { l, sw, b };
        }
        /// Casilla que activa un color + muestra + boton
        void ColorRow(Control p, string t, bool on, uint rgb, ref int y, Action<bool> setOn, Action<uint> setColor)
        {
            CheckBox c = new CheckBox(); c.Text = t; c.Checked = on; c.SetBounds(16, y + 3, 290, 26);
            c.CheckedChanged += delegate { setOn(c.Checked); onChange(); };
            Panel sw = new Panel(); sw.SetBounds(310, y + 2, 40, 26); sw.BorderStyle = BorderStyle.FixedSingle;
            sw.BackColor = Color.FromArgb((int)(0xFF000000 | rgb));
            Button b = new Button(); b.Text = "Color…"; b.SetBounds(358, y, 110, 30);
            b.Click += delegate
            {
                using (ColorDialog d = new ColorDialog())
                {
                    d.FullOpen = true; d.Color = sw.BackColor;
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        sw.BackColor = d.Color;
                        setColor((uint)d.Color.ToArgb() & 0xFFFFFF);
                        if (!c.Checked) c.Checked = true; else onChange();
                    }
                }
            };
            p.Controls.Add(c); p.Controls.Add(sw); p.Controls.Add(b);
            y += 40;
        }
        static void EnableAll(IEnumerable<Control> cs, bool on) { foreach (Control c in cs) c.Enabled = on; }

        // ================================================================ bloques comunes de cada zona
        void ZoneBackground(Control p, Zone z, ref int y, string note)
        {
            Header(p, "Fondo", ref y);
            List<Control> colorCtl = new List<Control>(), blurCtl = new List<Control>(), tintCtl = new List<Control>();
            ComboBox type = Combo(p, "Tipo de fondo", Gfx.BgNames, z.Bg, ref y, delegate (int v) { z.Bg = v; });

            colorCtl.AddRange(ColorPick(p, "Color de fondo", z.BgColor, ref y, delegate (uint v) { z.BgColor = v; }));

            // El boton de imagen esta SIEMPRE activo: al elegir una, el tipo pasa solo a "Imagen".
            Lbl(p, "Imagen de fondo", 16, y + 4, 210);
            TextBox path = new TextBox(); path.ReadOnly = true; path.Text = z.Image; path.SetBounds(228, y, 170, 26);
            Button browse = new Button(); browse.Text = "Elegir imagen…"; browse.SetBounds(404, y - 2, 124, 30);
            browse.Click += delegate { PickImage(z); };
            p.Controls.Add(path); p.Controls.Add(browse);
            y += 38;
            ComboBox fitCb = Combo(p, "Ajuste de la imagen", Gfx.FitNames, z.Fit, ref y, delegate (int v) { z.Fit = v; });

            blurCtl.Add(Slider(p, "Desenfoque", 0, 100, z.Blur, ref y, delegate (int v) { z.Blur = v; }));

            tintCtl.AddRange(ColorPick(p, "Capa de color encima", z.Tint & 0xFFFFFF, ref y,
                delegate (uint v) { z.Tint = (z.Tint & 0xFF000000) | v; }));
            tintCtl.Add(Slider(p, "Intensidad de la capa", 0, 100, (int)Math.Round(((z.Tint >> 24) & 0xFF) * 100.0 / 255), ref y,
                delegate (int v) { z.Tint = (z.Tint & 0x00FFFFFF) | ((uint)(v * 255 / 100) << 24); }));

            Action refresh = delegate
            {
                EnableAll(colorCtl, z.Bg == 1);
                EnableAll(blurCtl, z.Bg == 3); EnableAll(tintCtl, z.Bg >= 2);
            };
            type.SelectedIndexChanged += delegate
            {
                // Si la zona esta al 100 % el fondo no se veria: bajamos un poco la opacidad
                if (!syncing && z.Bg > 0) LowerOpacityFor(z);
                refresh();
                if (!syncing) SyncAll();
            };
            refresh();
            // Mantener esta pagina al dia si la imagen se cambia desde "Fondos de imagen"
            syncs.Add(delegate
            {
                if (type.SelectedIndex != z.Bg) type.SelectedIndex = z.Bg;
                if (fitCb.SelectedIndex != z.Fit) fitCb.SelectedIndex = z.Fit;
                path.Text = z.Image;
                refresh();
            });
            Note(p, note, ref y, 44);
        }

        // ---- imagenes: compartido por las paginas de cada zona y por "Fondos de imagen"
        readonly List<Action> syncs = new List<Action>();
        bool syncing;
        void SyncAll()
        {
            if (syncing) return;
            syncing = true;
            try { foreach (Action a in syncs) a(); } finally { syncing = false; }
        }

        void LowerOpacityFor(Zone z)
        {
            if (z == cfg.Windows) { z.Enabled = true; if (z.Opacity > 95) z.Opacity = 90; if (cfg.InactiveOpacity > 90) cfg.InactiveOpacity = 85; }
            else { z.Enabled = true; if (z.Opacity > 90) z.Opacity = 75; }
        }

        /// Abre el selector de imagen; si se elige una, la zona pasa a fondo "Imagen".
        bool PickImage(Zone z)
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Elige una imagen de fondo";
                d.Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|Todos los archivos|*.*";
                try
                {
                    d.InitialDirectory = z.Image.Length > 0 ? Path.GetDirectoryName(z.Image)
                                                            : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                }
                catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return false;
                Gfx.Forget(d.FileName);
                if (Gfx.Load(d.FileName) == null)
                {
                    Gfx.Forget(d.FileName);
                    MessageBox.Show(this, "No se pudo abrir esa imagen. Prueba con un archivo JPG, PNG o BMP.", "VidrioPC");
                    return false;
                }
                z.Image = d.FileName; z.Bg = 2;
                LowerOpacityFor(z);
                SyncAll();
                onChange();
                return true;
            }
        }

        Panel BuildBackgrounds()
        {
            Panel p = Page(); int y = 8;
            Note(p, "Elige una foto para cada parte. Se pone detrás y se ve a través de la transparencia " +
                    "(VidrioPC baja un poco la opacidad automáticamente para que se vea).", ref y, 44);
            ImageRow(p, "Barra de tareas", cfg.Taskbar, ref y);
            ImageRow(p, "Menú Inicio", cfg.Start, ref y);
            ImageRow(p, "Explorador de archivos", cfg.Explorer, ref y);
            ImageRow(p, "Demás ventanas", cfg.Windows, ref y);
            Note(p, "Más opciones (desenfoque, capa de color, borde) en la página de cada parte.", ref y, 24);
            return p;
        }

        void ImageRow(Control p, string title, Zone z, ref int y)
        {
            Header(p, title, ref y);
            PictureBox pb = new PictureBox(); pb.SetBounds(16, y, 160, 90);
            pb.SizeMode = PictureBoxSizeMode.Zoom; pb.BorderStyle = BorderStyle.FixedSingle; pb.BackColor = Color.FromArgb(32, 32, 32);
            pb.Cursor = Cursors.Hand;
            Label state = Lbl(p, "", 190, y, 340); state.Height = 24;
            Button pick = new Button(); pick.Text = "Elegir imagen…"; pick.SetBounds(190, y + 28, 150, 32);
            Button clear = new Button(); clear.Text = "Quitar"; clear.SetBounds(346, y + 28, 90, 32);
            ComboBox fit = new ComboBox(); fit.DropDownStyle = ComboBoxStyle.DropDownList; fit.Items.AddRange(Gfx.FitNames);
            fit.SelectedIndex = z.Fit; fit.SetBounds(190, y + 66, 150, 26);
            p.Controls.Add(pb); p.Controls.Add(pick); p.Controls.Add(clear); p.Controls.Add(fit);

            Action show = delegate
            {
                bool has = z.Bg == 2 && z.Image.Length > 0 && File.Exists(z.Image);
                pb.Image = has ? Gfx.Load(z.Image) : null;
                state.Text = has ? Path.GetFileName(z.Image) : "Sin imagen";
                state.ForeColor = has ? SystemColors.ControlText : SystemColors.GrayText;
                clear.Enabled = has;
                if (fit.SelectedIndex != z.Fit) fit.SelectedIndex = z.Fit;
            };
            syncs.Add(show);
            show();

            pick.Click += delegate { PickImage(z); };
            pb.Click += delegate { PickImage(z); };
            clear.Click += delegate { z.Bg = 0; SyncAll(); onChange(); };
            fit.SelectedIndexChanged += delegate { if (!syncing) { z.Fit = fit.SelectedIndex; SyncAll(); onChange(); } };
            y += 104;
        }

        void ZoneBorder(Control p, Zone z, ref int y, string note)
        {
            Header(p, "Borde", ref y);
            ColorRow(p, "Borde de color", z.Border, z.BorderColor, ref y,
                delegate (bool v) { z.Border = v; }, delegate (uint v) { z.BorderColor = v; });
            Slider(p, "Grosor del borde", 1, 12, z.BorderThick, ref y, delegate (int v) { z.BorderThick = v; }, " px");
            if (note != null) Note(p, note, ref y, 44);
        }

        void ZoneOpacity(Control p, Zone z, string what, ref int y)
        {
            Header(p, "Transparencia", ref y);
            CheckBox c = Check(p, what, z.Enabled, ref y, delegate (bool v) { z.Enabled = v; });
            TrackBar t = Slider(p, "Opacidad", 10, 100, z.Opacity, ref y, delegate (int v) { z.Opacity = v; });
            syncs.Add(delegate { c.Checked = z.Enabled; t.Value = Math.Max(10, Math.Min(100, z.Opacity)); });
        }

        const string BgNote = "El fondo se pone detrás y se ve a través de la transparencia: cuanto menor sea la opacidad, más se ve.";

        // ================================================================ paginas
        Panel BuildTaskbar()
        {
            Panel p = Page(); int y = 8;
            ZoneOpacity(p, cfg.Taskbar, "Barra de tareas transparente", ref y);
            Check(p, "Otra opacidad cuando haya una ventana maximizada", cfg.MaxEnabled, ref y, delegate (bool v) { cfg.MaxEnabled = v; });
            Slider(p, "   Opacidad (maximizada)", 10, 100, cfg.MaxOpacity, ref y, delegate (int v) { cfg.MaxOpacity = v; });
            ZoneBackground(p, cfg.Taskbar, ref y, BgNote);
            ZoneBorder(p, cfg.Taskbar, ref y, null);
            Header(p, "Efecto de Windows 10", ref y);
            Combo(p, "Efecto de fondo" + (Config.IsWin11 ? " (solo Win 10)" : ""), Modes, cfg.TaskbarMode, ref y, delegate (int v) { cfg.TaskbarMode = v; });
            Note(p, Config.IsWin11
                ? "En Windows 11 la opacidad hace que se vea el fondo a través de la barra (los iconos también se aclaran un poco). " +
                  "Una barra 100 % transparente con iconos sólidos solo se logra inyectándose en el Explorador, como TranslucentTB."
                : "La opacidad también aclara los iconos; el efecto de fondo solo cambia el fondo de la barra.", ref y, 66);
            return p;
        }

        Panel BuildStart()
        {
            Panel p = Page(); int y = 8;
            ZoneOpacity(p, cfg.Start, "Menú Inicio y Búsqueda transparentes", ref y);
            ZoneBackground(p, cfg.Start, ref y, BgNote + " Abre el menú Inicio para verlo.");
            ZoneBorder(p, cfg.Start, ref y, null);
            Header(p, "Más", ref y);
            Check(p, "Efectos de transparencia de Windows (acrílico del sistema)", SysSettings.Transparency, ref y,
                delegate (bool v) { SysSettings.Transparency = v; });
            Note(p, "Para rediseñar el contenido del Inicio (quitar secciones, cambiar tamaños) hace falta Windhawk, que se inyecta en Windows.", ref y, 44);
            return p;
        }

        Panel BuildExplorer()
        {
            Panel p = Page(); int y = 8;
            ZoneOpacity(p, cfg.Explorer, "Explorador de archivos transparente (también activo)", ref y);
            Combo(p, "Efecto en la barra de título", Backdrops, cfg.ExplorerBackdrop, ref y, delegate (int v) { cfg.ExplorerBackdrop = v; });
            ZoneBackground(p, cfg.Explorer, ref y,
                "\"Fondo de pantalla desenfocado\" da un efecto cristal parecido a ExplorerBlurMica, sin inyectarse en Windows.");
            ZoneBorder(p, cfg.Explorer, ref y, "Con 1 px se usa el borde nativo de Windows 11; con más grosor se dibuja alrededor.");
            return p;
        }

        Panel BuildWindows()
        {
            Panel p = Page(); int y = 8;
            Header(p, "Transparencia", ref y);
            CheckBox we = Check(p, "Hacer transparentes las ventanas de los programas", cfg.Windows.Enabled, ref y, delegate (bool v) { cfg.Windows.Enabled = v; });
            TrackBar wa = Slider(p, "Ventana activa", 10, 100, cfg.Windows.Opacity, ref y, delegate (int v) { cfg.Windows.Opacity = v; });
            TrackBar wi = Slider(p, "Ventanas en segundo plano", 10, 100, cfg.InactiveOpacity, ref y, delegate (int v) { cfg.InactiveOpacity = v; });
            syncs.Add(delegate { we.Checked = cfg.Windows.Enabled; wa.Value = cfg.Windows.Opacity; wi.Value = cfg.InactiveOpacity; });
            Check(p, "No tocar juegos / vídeos en pantalla completa", cfg.SkipFullscreen, ref y, delegate (bool v) { cfg.SkipFullscreen = v; });
            ZoneBackground(p, cfg.Windows, ref y, BgNote);
            ZoneBorder(p, cfg.Windows, ref y, "Con 1 px se usa el borde nativo de Windows 11; con más grosor se dibuja alrededor.");

            Header(p, "Programas", ref y);
            Combo(p, "Aplicar a", new string[] { "Todos los programas (menos los excluidos)", "Solo los programas de la lista" },
                cfg.WindowsMode, ref y, delegate (int v) { cfg.WindowsMode = v; });
            Lbl(p, "Lista de programas (uno por línea, ej: notepad, spotify)", 16, y, 520); y += 24;
            TextBox inc = new TextBox(); inc.Multiline = true; inc.ScrollBars = ScrollBars.Vertical;
            inc.SetBounds(16, y, 512, 70); inc.Text = string.Join("\r\n", cfg.Inclusions.ToArray());
            inc.TextChanged += delegate { cfg.Inclusions = Config.ParseList(inc.Text); onChange(); };
            p.Controls.Add(inc); y += 78;
            Note(p, "Tip: clic derecho en el icono de VidrioPC (junto al reloj) para añadir o quitar el último programa que usaste.", ref y, 44);
            Lbl(p, "Excluidos: nunca se tocan (uno por línea, ej: chrome, obs64)", 16, y, 520); y += 24;
            TextBox ex = new TextBox(); ex.Multiline = true; ex.ScrollBars = ScrollBars.Vertical;
            ex.SetBounds(16, y, 512, 70); ex.Text = string.Join("\r\n", cfg.Exclusions.ToArray());
            ex.TextChanged += delegate { cfg.Exclusions = Config.ParseList(ex.Text); onChange(); };
            p.Controls.Add(ex); y += 78;
            Lbl(p, "Opacidad por programa (programa:porcentaje, ej: notepad:70)", 16, y, 520); y += 24;
            TextBox ru = new TextBox(); ru.Multiline = true; ru.ScrollBars = ScrollBars.Vertical;
            ru.SetBounds(16, y, 512, 70);
            List<string> rl = new List<string>();
            foreach (KeyValuePair<string, int> kv in cfg.Rules) rl.Add(kv.Key + ":" + kv.Value);
            ru.Text = string.Join("\r\n", rl.ToArray());
            ru.TextChanged += delegate { cfg.Rules = Config.ParseRules(ru.Text); onChange(); };
            p.Controls.Add(ru); y += 78;
            Note(p, "Tip: con Ctrl+Alt+S guardas aquí la opacidad actual de la ventana activa.", ref y, 24);
            return p;
        }

        Panel BuildStyle()
        {
            Panel p = Page(); int y = 8;
            Header(p, "Efectos (como Mica For Everyone)", ref y);
            Combo(p, "Efecto de la barra de título", Backdrops, cfg.Backdrop, ref y, delegate (int v) { cfg.Backdrop = v; });
            Check(p, "Extender el efecto a toda la ventana (experimental)", cfg.ExtendFrame, ref y, delegate (bool v) { cfg.ExtendFrame = v; });
            Check(p, "Barra de título oscura en todas las ventanas", cfg.DarkTitle, ref y, delegate (bool v) { cfg.DarkTitle = v; });
            Combo(p, "Esquinas de las ventanas", CornerNames, cfg.Corners, ref y, delegate (int v) { cfg.Corners = v; });
            Header(p, "Colores del título", ref y);
            ColorRow(p, "Color de la barra de título", cfg.CaptionEnabled, cfg.CaptionColor, ref y,
                delegate (bool v) { cfg.CaptionEnabled = v; }, delegate (uint v) { cfg.CaptionColor = v; });
            ColorRow(p, "Color del texto del título", cfg.TitleTextEnabled, cfg.TitleTextColor, ref y,
                delegate (bool v) { cfg.TitleTextEnabled = v; }, delegate (uint v) { cfg.TitleTextColor = v; });
            Note(p, "Se aplican a todas las ventanas y al Explorador (menos los programas excluidos). \"Extender a toda la ventana\" " +
                    "funciona bien en unas apps y en otras puede verse raro; si pasa, desactívalo.", ref y, 66);
            return p;
        }

        Panel BuildSystem()
        {
            Panel p = Page(); int y = 8;
            Note(p, "Estos ajustes cambian Windows directamente (igual que Configuración > Personalización) y se aplican al momento.", ref y, 44);
            Header(p, "Tema y colores", ref y);
            Combo(p, "Modo de Windows", new string[] { "Claro", "Oscuro" }, SysSettings.SystemDark ? 1 : 0, ref y, delegate (int v) { SysSettings.SystemDark = v == 1; });
            Combo(p, "Modo de las aplicaciones", new string[] { "Claro", "Oscuro" }, SysSettings.AppsDark ? 1 : 0, ref y, delegate (int v) { SysSettings.AppsDark = v == 1; });
            Check(p, "Efectos de transparencia", SysSettings.Transparency, ref y, delegate (bool v) { SysSettings.Transparency = v; });
            ColorPick(p, "Color de acento", SysSettings.Accent, ref y, delegate (uint v) { SysSettings.Accent = v; });
            Check(p, "Color de acento en Inicio y barra de tareas", SysSettings.AccentOnTaskbar, ref y, delegate (bool v) { SysSettings.AccentOnTaskbar = v; });
            Check(p, "Color de acento en las barras de título", SysSettings.AccentOnTitleBars, ref y, delegate (bool v) { SysSettings.AccentOnTitleBars = v; });

            Header(p, "Barra de tareas", ref y);
            Combo(p, "Alineación de los iconos", new string[] { "Centro", "Izquierda" }, SysSettings.TaskbarLeft ? 1 : 0, ref y, delegate (int v) { SysSettings.TaskbarLeft = v == 1; });
            Check(p, "Ocultar automáticamente la barra de tareas", SysSettings.AutoHide, ref y, delegate (bool v) { SysSettings.AutoHide = v; });
            Combo(p, "Búsqueda", new string[] { "Oculta", "Solo icono", "Cuadro de búsqueda", "Icono y etiqueta" }, SysSettings.SearchMode, ref y, delegate (int v) { SysSettings.SearchMode = v; });
            Check(p, "Botón Vista de tareas", SysSettings.TaskView, ref y, delegate (bool v) { SysSettings.TaskView = v; });
            Check(p, "Mostrar segundos en el reloj", SysSettings.ClockSeconds, ref y, delegate (bool v) { SysSettings.ClockSeconds = v; });

            Button re = new Button(); re.Text = "Reiniciar el Explorador (si algo no se actualiza)"; re.SetBounds(16, y, 400, 34);
            re.Click += delegate
            {
                if (MessageBox.Show(this, "Se cerrarán las ventanas del Explorador de archivos abiertas y la barra de tareas se recargará. ¿Continuar?",
                    "VidrioPC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    SysSettings.RestartExplorer();
            };
            p.Controls.Add(re); y += 44;
            return p;
        }

        Panel BuildGeneral()
        {
            Panel p = Page(); int y = 8;
            Header(p, "Inicio", ref y);
            bool auto = false; try { auto = Config.Autostart; } catch { }
            Check(p, "Iniciar VidrioPC al encender el PC", auto, ref y, delegate (bool v)
            {
                try { Config.Autostart = v; } catch (Exception e) { MessageBox.Show(this, e.Message, "VidrioPC"); }
            });
            Check(p, "Activar atajos de teclado", cfg.Hotkeys, ref y, delegate (bool v) { cfg.Hotkeys = v; });
            Lbl(p, "Frecuencia de actualización (ms)", 16, y + 4, 210);
            NumericUpDown n = new NumericUpDown(); n.Minimum = 100; n.Maximum = 5000; n.Increment = 100;
            n.Value = cfg.Interval; n.SetBounds(228, y, 100, 26);
            n.ValueChanged += delegate { cfg.Interval = (int)n.Value; onChange(); };
            p.Controls.Add(n); y += 44;

            Header(p, "Atajos de teclado", ref y);
            Note(p,
                "Ctrl + Alt + ↑     Más opaca la ventana activa\r\n" +
                "Ctrl + Alt + ↓     Más transparente la ventana activa\r\n" +
                "Ctrl + Alt + 0     Volver la ventana activa a lo normal\r\n" +
                "Ctrl + Alt + S     Guardar la opacidad para ese programa\r\n" +
                "Ctrl + Alt + P     Pausar / reanudar VidrioPC", ref y, 110);

            Header(p, "Atajos rápidos", ref y);
            Button only = new Button(); only.Text = "Solo bordes de color (quitar todas las transparencias)"; only.SetBounds(16, y, 512, 34);
            only.Click += delegate
            {
                foreach (Zone z in cfg.Zones().Values) { z.Enabled = false; z.Bg = 0; z.Border = true; }
                cfg.MaxEnabled = false; cfg.TaskbarMode = 0;
                onChange();
                if (Reopen != null) Reopen();
            };
            p.Controls.Add(only); y += 42;
            Button reset = new Button(); reset.Text = "Restablecer todos los ajustes de VidrioPC"; reset.SetBounds(16, y, 512, 34);
            reset.Click += delegate
            {
                if (MessageBox.Show(this, "¿Volver a los ajustes iniciales de VidrioPC? (no cambia los ajustes de Windows)", "VidrioPC",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                Config d = new Config();
                foreach (KeyValuePair<string, Zone> kv in d.Zones()) CopyZone(kv.Value, cfg.Zones()[kv.Key]);
                cfg.TaskbarMode = d.TaskbarMode; cfg.TaskbarColor = d.TaskbarColor; cfg.MaxEnabled = d.MaxEnabled; cfg.MaxOpacity = d.MaxOpacity;
                cfg.InactiveOpacity = d.InactiveOpacity; cfg.SkipFullscreen = d.SkipFullscreen; cfg.Exclusions = d.Exclusions; cfg.Rules = d.Rules;
                cfg.Backdrop = d.Backdrop; cfg.ExplorerBackdrop = d.ExplorerBackdrop; cfg.ExtendFrame = d.ExtendFrame; cfg.DarkTitle = d.DarkTitle;
                cfg.Corners = d.Corners; cfg.CaptionEnabled = d.CaptionEnabled; cfg.TitleTextEnabled = d.TitleTextEnabled;
                onChange();
                if (Reopen != null) Reopen();
            };
            p.Controls.Add(reset); y += 42;
            Button open = new Button(); open.Text = "Abrir carpeta de configuración"; open.SetBounds(16, y, 260, 34);
            open.Click += delegate { Directory.CreateDirectory(Config.Dir); Process.Start("explorer.exe", Config.Dir); };
            p.Controls.Add(open); y += 42;
            return p;
        }

        static void CopyZone(Zone s, Zone d)
        {
            d.Enabled = s.Enabled; d.Opacity = s.Opacity; d.Bg = s.Bg; d.BgColor = s.BgColor; d.Image = s.Image; d.Fit = s.Fit;
            d.Blur = s.Blur; d.Tint = s.Tint; d.Border = s.Border; d.BorderColor = s.BorderColor; d.BorderThick = s.BorderThick;
        }
    }
}
