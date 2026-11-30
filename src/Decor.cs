// VidrioPC - dibujo de fondos (color, imagen, fondo de pantalla desenfocado) y bordes
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VidrioPC
{
    static class Gfx
    {
        public static readonly string[] FitNames = { "Rellenar", "Estirar", "Centrar", "Mosaico" };
        public static readonly string[] BgNames = { "Ninguno", "Color sólido", "Imagen", "Fondo de pantalla desenfocado (cristal)" };
        static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>();

        /// Carga una imagen sin bloquear el archivo y la reduce si es enorme.
        public static Image Load(string path)
        {
            Image img;
            if (cache.TryGetValue(path, out img)) return img;
            img = LoadFresh(path, 3840);
            cache[path] = img;
            return img;
        }
        public static void Forget(string path) { cache.Remove(path); }

        static Image LoadFresh(string path, int max)
        {
            try
            {
                using (FileStream fs = File.OpenRead(path))
                using (Image src = Image.FromStream(fs))
                {
                    double s = Math.Min(1.0, (double)max / Math.Max(src.Width, src.Height));
                    return new Bitmap(src, Math.Max(1, (int)(src.Width * s)), Math.Max(1, (int)(src.Height * s)));
                }
            }
            catch { return null; }
        }

        public static void Draw(Graphics g, Image img, Rectangle r, int fit)
        {
            if (img == null || r.Width <= 0 || r.Height <= 0) return;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            switch (fit)
            {
                case 1: g.DrawImage(img, r); break;
                case 2: g.DrawImage(img, r.X + (r.Width - img.Width) / 2, r.Y + (r.Height - img.Height) / 2, img.Width, img.Height); break;
                case 3:
                    using (TextureBrush tb = new TextureBrush(img)) { tb.TranslateTransform(r.X, r.Y); g.FillRectangle(tb, r); }
                    break;
                default:
                    float s = Math.Max(r.Width / (float)img.Width, r.Height / (float)img.Height);
                    float w = img.Width * s, h = img.Height * s;
                    g.DrawImage(img, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
                    break;
            }
        }

        public static GraphicsPath Rounded(Rectangle r, int rad)
        {
            GraphicsPath p = new GraphicsPath();
            if (rad <= 0) { p.AddRectangle(r); return p; }
            int d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // ------------------------------------------------ fondo de pantalla desenfocado
        // Se guarda pequeno (el desenfoque no necesita resolucion) y se amplia al dibujar.
        class Wall { public Bitmap Bmp; public double Factor; }
        static readonly Dictionary<int, Wall> walls = new Dictionary<int, Wall>();
        static DateTime wallChecked = DateTime.MinValue;
        static string wallKey = "";
        public static int WallVersion;

        static string WallpaperPath()
        {
            string p = "";
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
                    p = k == null ? "" : (k.GetValue("WallPaper") as string ?? "");
            }
            catch { }
            if (p.Length == 0 || !File.Exists(p))
                p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper");
            return p;
        }

        /// Comprueba (como mucho cada 15 s) si el fondo de pantalla cambio.
        public static void CheckWallpaper()
        {
            if ((DateTime.Now - wallChecked).TotalSeconds < 15) return;
            wallChecked = DateTime.Now;
            string p = WallpaperPath();
            string key = p + "|" + (File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks : 0) + "|" + SystemInformation.VirtualScreen;
            if (key != wallKey)
            {
                wallKey = key;
                foreach (Wall w in walls.Values) if (w.Bmp != null) w.Bmp.Dispose();
                walls.Clear();
                WallVersion++;
            }
        }

        static Wall GetWall(int blur)
        {
            Wall w;
            if (walls.TryGetValue(blur, out w)) return w;
            w = new Wall();
            Rectangle vs = SystemInformation.VirtualScreen;
            w.Factor = 1 + blur * 0.3;                    // 1x .. 31x mas pequeno
            int bw = Math.Max(2, (int)(vs.Width / w.Factor)), bh = Math.Max(2, (int)(vs.Height / w.Factor));
            Image src = LoadFresh(WallpaperPath(), 3840);
            Bitmap full = new Bitmap(bw, bh);
            using (Graphics g = Graphics.FromImage(full))
            {
                g.Clear(Color.Black);
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                if (src != null)
                    foreach (Screen s in Screen.AllScreens)
                    {
                        Rectangle b = s.Bounds;
                        Rectangle d = new Rectangle((int)((b.X - vs.X) / w.Factor), (int)((b.Y - vs.Y) / w.Factor),
                                                    (int)Math.Ceiling(b.Width / w.Factor), (int)Math.Ceiling(b.Height / w.Factor));
                        g.SetClip(d);
                        Draw(g, src, d, 0);
                        g.ResetClip();
                    }
            }
            if (src != null) src.Dispose();
            // Pasada extra de suavizado para que el desenfoque sea uniforme
            if (blur > 0)
            {
                Bitmap half = new Bitmap(Math.Max(1, bw / 2), Math.Max(1, bh / 2));
                using (Graphics g = Graphics.FromImage(half)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(full, 0, 0, half.Width, half.Height); }
                using (Graphics g = Graphics.FromImage(full)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(half, 0, 0, bw, bh); }
                half.Dispose();
            }
            w.Bmp = full;
            walls[blur] = w;
            return w;
        }

        /// Dibuja en 'dest' (coordenadas locales) la parte del fondo de pantalla que hay en 'screen' (coordenadas de pantalla).
        public static void DrawWallpaper(Graphics g, Rectangle dest, Rectangle screen, int blur)
        {
            Wall w = GetWall(blur);
            if (w.Bmp == null) return;
            Rectangle vs = SystemInformation.VirtualScreen;
            RectangleF src = new RectangleF((float)((screen.X - vs.X) / w.Factor), (float)((screen.Y - vs.Y) / w.Factor),
                                            (float)(screen.Width / w.Factor), (float)(screen.Height / w.Factor));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(w.Bmp, dest, src, GraphicsUnit.Pixel);
        }
    }

    /// Ventana invisible al raton que se coloca justo DETRAS de otra (barra, Inicio, ventana) y dibuja
    /// un fondo debajo (se ve a traves de la transparencia) y/o un borde de color alrededor.
    class DecorWindow : Form
    {
        static readonly Color Key = Color.FromArgb(255, 1, 0, 1);
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public readonly IntPtr Target;
        readonly Engine.DecorKind kind;
        string spec = "";
        int bg, fit, blur, thick, radius; Image img; Color bgColor, tint, borderColor; bool border;
        Bitmap rendered; Point renderedAt; int renderedWall;
        Rectangle startRect; bool startWasOpen; DateTime startOpenedAt; int ticks;
        static Rectangle lastStartRect;

        public DecorWindow(IntPtr target, Engine.DecorKind k)
        {
            Target = target; kind = k;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Key; TransparencyKey = Key;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Bounds = new Rectangle(-32000, -32000, 1, 1);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80 | 0x08000000 | 0x20 | 0x80000; // toolwindow | noactivate | transparente al raton | layered
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        int T { get { return border ? thick : 0; } }

        public void Configure(Zone z, bool hasBorder, int rad, bool topmost)
        {
            int th = (int)Math.Round(z.BorderThick * Native.Scale(Target));
            int b = z.HasBg ? z.Bg : 0;
            string s = b + "|" + z.BgColor + "|" + z.Image + "|" + z.Fit + "|" + z.Blur + "|" + z.Tint + "|" +
                       hasBorder + "|" + z.BorderColor + "|" + th + "|" + rad + "|" + topmost;
            if (s == spec) return;
            spec = s;
            bg = b; fit = z.Fit; blur = z.Blur; thick = th; radius = rad; border = hasBorder;
            img = bg == 2 ? Gfx.Load(z.Image) : null;
            bgColor = Color.FromArgb((int)(0xFF000000 | z.BgColor));
            tint = Color.FromArgb(unchecked((int)z.Tint));
            borderColor = Color.FromArgb((int)(0xFF000000 | z.BorderColor));
            if (TopMost != topmost) TopMost = topmost;
            Drop();
            Follow(true);
        }

        void Drop() { if (rendered != null) { rendered.Dispose(); rendered = null; } Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Size sz = ClientSize;
            if (sz.Width <= 1 || sz.Height <= 1) return;
            if (rendered == null || rendered.Size != sz || (bg == 3 && (renderedAt != Location || renderedWall != Gfx.WallVersion)))
            {
                if (rendered != null) rendered.Dispose();
                rendered = new Bitmap(sz.Width, sz.Height);
                renderedAt = Location; renderedWall = Gfx.WallVersion;
                using (Graphics g = Graphics.FromImage(rendered))
                {
                    g.SmoothingMode = SmoothingMode.None;   // sin antialias: el color clave no deja halos
                    g.Clear(Key);
                    Rectangle outer = new Rectangle(0, 0, sz.Width, sz.Height);
                    Rectangle inner = Rectangle.Inflate(outer, -T, -T);
                    if (border)
                        using (GraphicsPath p = Gfx.Rounded(outer, radius > 0 ? radius + T : 0))
                        using (SolidBrush br = new SolidBrush(borderColor)) g.FillPath(br, p);
                    using (GraphicsPath ip = Gfx.Rounded(inner, radius))
                    {
                        using (SolidBrush k = new SolidBrush(Key)) g.FillPath(k, ip);
                        if (bg != 0)
                        {
                            g.SetClip(ip);
                            if (bg == 1) using (SolidBrush br = new SolidBrush(bgColor)) g.FillRectangle(br, inner);
                            else if (bg == 2) { using (SolidBrush bl = new SolidBrush(Color.Black)) g.FillRectangle(bl, inner); Gfx.Draw(g, img, inner, fit); }
                            else if (bg == 3) Gfx.DrawWallpaper(g, inner, new Rectangle(Location.X + T, Location.Y + T, inner.Width, inner.Height), blur);
                            if (bg >= 2 && tint.A > 0) using (SolidBrush br = new SolidBrush(tint)) g.FillRectangle(br, inner);
                            g.ResetClip();
                        }
                    }
                }
            }
            e.Graphics.DrawImageUnscaled(rendered, 0, 0);
        }

        /// Rectangulo visible del menu Inicio (su ventana ocupa toda la pantalla; el menu es solo una parte).
        Rectangle StartMenuRect()
        {
            try
            {
                double sc = Native.Scale(Target);
                System.Windows.Automation.AutomationElement root = System.Windows.Automation.AutomationElement.FromHandle(Target);
                System.Windows.Automation.AutomationElement sb = root.FindFirst(System.Windows.Automation.TreeScope.Descendants,
                    new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.AutomationIdProperty, "SearchBoxToggleButton"));
                System.Windows.Automation.AutomationElement tl = root.FindFirst(System.Windows.Automation.TreeScope.Descendants,
                    new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.AutomationIdProperty, "TopLevelRoot"));
                if (sb == null || tl == null) return Rectangle.Empty;
                System.Windows.Rect a = tl.Current.BoundingRectangle, s = sb.Current.BoundingRectangle;
                if (a.IsEmpty || s.IsEmpty) return Rectangle.Empty;
                Rectangle wa = Screen.FromHandle(Target).WorkingArea;
                return Rectangle.FromLTRB((int)a.Left, (int)(s.Top - 17 * sc), (int)a.Right, (int)(wa.Bottom - 12 * sc));
            }
            catch { return Rectangle.Empty; }
        }

        public void Follow() { Follow(false); }

        void Follow(bool force)
        {
            ticks++;
            Rectangle r;
            IntPtr after = Target;
            if (kind == Engine.DecorKind.Start)
            {
                bool open = Native.IsWindowVisible(Target) && !Native.IsCloaked(Target);
                if (!open) { startWasOpen = false; if (Visible) Hide(); return; }
                if (!startWasOpen) { startWasOpen = true; startOpenedAt = DateTime.Now; startRect = lastStartRect; }
                // Esperamos a que termine la animacion de apertura antes de medir
                if ((DateTime.Now - startOpenedAt).TotalMilliseconds > 350 && (startRect.IsEmpty || ticks % 25 == 0 || force))
                {
                    Rectangle m = StartMenuRect();
                    if (!m.IsEmpty) { startRect = m; lastStartRect = m; }
                }
                if (startRect.IsEmpty) return;
                r = startRect;
                after = HWND_TOPMOST;
            }
            else
            {
                if (!Native.IsWindowVisible(Target) || Native.IsIconic(Target) || Native.IsCloaked(Target))
                { if (Visible) Hide(); return; }
                r = kind == Engine.DecorKind.Taskbar ? Native.WinRect(Target) : Native.FrameBounds(Target);
            }

            Rectangle b = Rectangle.Inflate(r, T, T);
            bool zOk = kind == Engine.DecorKind.Start ? (ticks % 10 != 0) : Native.GetWindow(Target, 2) == Handle;
            if (!Visible) { Show(); force = true; }
            if (force || b != Bounds || !zOk)
                Native.SetWindowPos(Handle, after, b.X, b.Y, b.Width, b.Height, Native.SWP_NOACTIVATE);
            if (bg == 3 && (renderedAt != Location || renderedWall != Gfx.WallVersion)) Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && rendered != null) { rendered.Dispose(); rendered = null; }
            base.Dispose(disposing);
        }
    }
}
