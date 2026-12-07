using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ParkingSystem.App.UI
{
    /// <summary>
    /// ألوان وخطوط البرنامج في مكان واحد (نفس ألوان التصميم الثالث).
    /// لتغيير شكل البرنامج كاملًا غيّر القيم هنا فقط.
    /// </summary>
    public static class Theme
    {
        public static readonly Color Background = Color.FromArgb(0xF3, 0xEE, 0xE4); // رملي فاتح
        public static readonly Color Card = Color.White;
        public static readonly Color Brand = Color.FromArgb(0x0F, 0x5C, 0x43);      // أخضر
        public static readonly Color BrandDark = Color.FromArgb(0x0B, 0x46, 0x33);
        public static readonly Color BrandLight = Color.FromArgb(0xE3, 0xF1, 0xEA);
        public static readonly Color Amber = Color.FromArgb(0xE8, 0xA3, 0x3D);      // برتقالي للخروج
        public static readonly Color Ink = Color.FromArgb(0x1B, 0x1B, 0x18);        // نص أساسي
        public static readonly Color Muted = Color.FromArgb(0x5C, 0x57, 0x4D);      // نص ثانوي
        public static readonly Color Border = Color.FromArgb(0xCF, 0xC6, 0xB4);
        public static readonly Color Field = Color.FromArgb(0xFB, 0xF9, 0xF4);      // خلفية الحقول
        public static readonly Color Chip = Color.FromArgb(0xEF, 0xE8, 0xDA);
        public static readonly Color Danger = Color.FromArgb(0x8A, 0x1C, 0x12);
        public static readonly Color DangerLight = Color.FromArgb(0xFD, 0xEC, 0xEA);

        private static string fontName;

        /// <summary>يستخدم خط Cairo إذا كان مثبتًا، وإلا Segoe UI (موجود في كل نسخ ويندوز ويدعم العربية).</summary>
        public static string FontName
        {
            get
            {
                if (fontName == null)
                {
                    fontName = "Segoe UI";
                    using (var fonts = new InstalledFontCollection())
                    {
                        foreach (FontFamily f in fonts.Families)
                        {
                            if (f.Name == "Cairo") { fontName = "Cairo"; break; }
                        }
                    }
                }
                return fontName;
            }
        }

        public static Font Font(float size, bool bold = false)
        {
            return new Font(FontName, size, bold ? FontStyle.Bold : FontStyle.Regular);
        }

        /// <summary>يرسم مستطيلًا بزوايا دائرية.</summary>
        public static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Color Darker(Color c, double amount)
        {
            return Color.FromArgb(c.A, (int)(c.R * (1 - amount)), (int)(c.G * (1 - amount)), (int)(c.B * (1 - amount)));
        }
    }

    /// <summary>لوحة بيضاء بزوايا دائرية (البطاقة المستخدمة في كل الشاشات).</summary>
    public class CardPanel : Panel
    {
        public int Radius { get; set; }
        public Color BorderColor { get; set; }
        public bool DashedBorder { get; set; }

        public CardPanel()
        {
            Radius = 18;
            BorderColor = Color.Empty;
            BackColor = Theme.Card;
            Padding = new Padding(20);
            Margin = new Padding(8);
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color outside = Parent != null ? Parent.BackColor : Theme.Background;
            e.Graphics.Clear(outside);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedRect(rect, Radius))
            using (var brush = new SolidBrush(BackColor))
            {
                e.Graphics.FillPath(brush, path);
                if (BorderColor != Color.Empty)
                {
                    using (var pen = new Pen(BorderColor, 2))
                    {
                        if (DashedBorder) pen.DashStyle = DashStyle.Dash;
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            }
        }
    }

    /// <summary>زر بزوايا دائرية مع نص فرعي اختياري تحت النص الرئيسي.</summary>
    public class RoundButton : Button
    {
        private bool hover;
        private bool pressed;

        public int Radius { get; set; }
        public string SubText { get; set; }
        public Font SubFont { get; set; }
        public Color BorderLineColor { get; set; }

        public RoundButton()
        {
            Radius = 14;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            BorderLineColor = Color.Empty;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill = BackColor;
            if (!Enabled) fill = Theme.Chip;
            else if (pressed) fill = Theme.Darker(BackColor, 0.15);
            else if (hover) fill = Theme.Darker(BackColor, 0.07);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.RoundedRect(rect, Radius))
            {
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);

                Color line = Focused && Enabled ? Theme.Darker(fill, 0.35) : BorderLineColor;
                if (line != Color.Empty)
                {
                    using (var pen = new Pen(line, 2)) g.DrawPath(pen, path);
                }
            }

            Color textColor = Enabled ? ForeColor : Theme.Muted;
            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak |
                                    TextFormatFlags.NoPrefix | TextFormatFlags.RightToLeft;

            if (string.IsNullOrEmpty(SubText))
            {
                TextRenderer.DrawText(g, Text, Font, rect, textColor, flags | TextFormatFlags.VerticalCenter);
            }
            else
            {
                Font sub = SubFont ?? Theme.Font(11);
                Size mainSize = TextRenderer.MeasureText(Text, Font);
                Size subSize = TextRenderer.MeasureText(SubText, sub);
                int top = (Height - mainSize.Height - subSize.Height - 4) / 2;
                TextRenderer.DrawText(g, Text, Font, new Rectangle(0, top, Width, mainSize.Height), textColor, flags);
                TextRenderer.DrawText(g, Digits.Latin(SubText), sub, new Rectangle(0, top + mainSize.Height + 4, Width, subSize.Height), textColor, flags);
            }
        }
    }
}
