// EVA Control - the tray icon and the dark tray menu.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EvaControl
{
    static class TrayIcons
    {
        // Same colours as the window (the headset's LED colours).
        public static readonly Color Dongle = Color.FromArgb(0x3D, 0xDC, 0x84);
        public static readonly Color Bluetooth = Color.FromArgb(0x4D, 0x9B, 0xFF);
        public static readonly Color Wired = Color.FromArgb(0xFF, 0xB0, 0x3B);
        public static readonly Color None = Color.FromArgb(0x7A, 0x80, 0x8A);
        public static readonly Color Red = Color.FromArgb(0xFF, 0x5A, 0x52);

        [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int index, uint dpi);
        [DllImport("user32.dll")] static extern uint GetDpiForSystem();
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        /// Pixel size Windows shows tray icons at on this screen (16 at 100 %, 20 at 125 %, 24 at 150 % ...).
        public static int SizeFor(NotifyIcon _)
        {
            try { return Math.Max(16, Math.Min(64, GetSystemMetricsForDpi(49 /*SM_CXSMICON*/, GetDpiForSystem()))); }
            catch { return 16; }
        }

        /// battery: 0-100 or -1 unknown; live: read just now (else last known, drawn dimmer).
        public static Icon Draw(int px, Mode mode, int battery, bool live, bool charging, bool muted)
        {
            Color led = mode == Mode.Dongle ? Dongle : mode == Mode.Bluetooth ? Bluetooth : mode == Mode.Wired ? Wired : None;
            const int S = 4;                                // draw 4x larger, then scale down: smooth edges
            int big = px * S;
            using (var hi = new Bitmap(big, big))
            {
                using (var g = Graphics.FromImage(hi))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float u = big / 32f;                    // drawing units: a 32 x 32 grid
                    bool showBar = battery >= 0;
                    float lift = showBar ? 2.6f : 0f;       // headset moves up a little to make room for the bar

                    // headset: band + two ear cups (same shape as the app's logo)
                    using (var band = new Pen(led, 3.0f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        var path = new GraphicsPath();
                        path.AddLine(6.5f * u, (19.5f - lift) * u, 6.5f * u, (16f - lift) * u);
                        path.AddArc(6.5f * u, (6.5f - lift) * u, 19f * u, 19f * u, 180, 180);
                        path.AddLine(25.5f * u, (16f - lift) * u, 25.5f * u, (19.5f - lift) * u);
                        g.DrawPath(band, path);
                    }
                    using (var cup = new SolidBrush(led))
                    {
                        g.FillPath(cup, Rounded(3.5f * u, (16.5f - lift) * u, 7f * u, 10.5f * u, 3f * u));
                        g.FillPath(cup, Rounded(21.5f * u, (16.5f - lift) * u, 7f * u, 10.5f * u, 3f * u));
                    }

                    // battery bar
                    if (showBar)
                    {
                        Color fill = battery <= 20 ? Red : charging ? Wired : led;
                        if (!live && !charging) fill = Color.FromArgb(170, fill);        // last known value: a bit dimmer
                        using (var track = new SolidBrush(Color.FromArgb(150, 40, 42, 48)))
                            g.FillPath(track, Rounded(3f * u, 27.6f * u, 26f * u, 3.8f * u, 1.9f * u));
                        float w = Math.Max(3.8f, 26f * Math.Min(100, battery) / 100f);
                        using (var b = new SolidBrush(fill))
                            g.FillPath(b, Rounded(3f * u, 27.6f * u, w * u, 3.8f * u, 1.9f * u));
                    }

                    // microphone muted: red dot with a dark ring, top right
                    if (muted)
                    {
                        using (var ring = new SolidBrush(Color.FromArgb(0x13, 0x14, 0x18)))
                            g.FillEllipse(ring, 18.5f * u, 0.5f * u, 13f * u, 13f * u);
                        using (var red = new SolidBrush(Red))
                            g.FillEllipse(red, 20.5f * u, 2.5f * u, 9f * u, 9f * u);
                    }
                }
                using (var small = new Bitmap(px, px))
                {
                    using (var g = Graphics.FromImage(small))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(hi, 0, 0, px, px);
                    }
                    IntPtr h = small.GetHicon();
                    Icon ic = (Icon)Icon.FromHandle(h).Clone();
                    DestroyIcon(h);
                    return ic;
                }
            }
        }

        static GraphicsPath Rounded(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            float d = Math.Min(r * 2, Math.Min(w, h));
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// Dark tray menu in the window's colours.
    sealed class DarkMenu : ToolStripProfessionalRenderer
    {
        static readonly Color Bg = Color.FromArgb(0x1A, 0x1C, 0x21), Hover = Color.FromArgb(0x26, 0x2A, 0x31),
                              Line = Color.FromArgb(0x2A, 0x2D, 0x34), Text = Color.FromArgb(0xE9, 0xEA, 0xEE), Dim = Color.FromArgb(0x8B, 0x90, 0x9A);

        public DarkMenu() : base(new Colors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Text : Dim;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Dim; base.OnRenderArrow(e); }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            using (var b = new SolidBrush(TrayIcons.Dongle))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float d = Math.Min(r.Width, r.Height) * 0.36f;
                e.Graphics.FillEllipse(b, r.X + (r.Width - d) / 2, r.Y + (r.Height - d) / 2, d, d);   // a small LED instead of a tick
            }
        }

        sealed class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Bg;
            public override Color MenuBorder => Line;
            public override Color MenuItemBorder => Hover;
            public override Color MenuItemSelected => Hover;
            public override Color MenuItemSelectedGradientBegin => Hover;
            public override Color MenuItemSelectedGradientEnd => Hover;
            public override Color MenuItemPressedGradientBegin => Hover;
            public override Color MenuItemPressedGradientEnd => Hover;
            public override Color ImageMarginGradientBegin => Bg;
            public override Color ImageMarginGradientMiddle => Bg;
            public override Color ImageMarginGradientEnd => Bg;
            public override Color SeparatorDark => Line;
            public override Color SeparatorLight => Bg;
            public override Color CheckBackground => Bg;
            public override Color CheckSelectedBackground => Hover;
            public override Color CheckPressedBackground => Hover;
        }
    }
}
