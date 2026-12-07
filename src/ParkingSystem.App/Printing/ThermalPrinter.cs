using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Windows.Forms;
using ParkingSystem.Core.Models;
using ParkingSystem.Core.Services;
using QRCoder;

namespace ParkingSystem.App.Printing
{
    /// <summary>
    /// طباعة الإيصالات على الطابعة الحرارية (80 مم أو 58 مم).
    ///
    /// نستخدم PrintDocument العادية في ويندوز، فتعمل مع أي طابعة حرارية لها تعريف (Driver)
    /// مثل XPrinter و Epson، وتطبع العربي بشكل سليم.
    ///
    /// محتوى الإيصال يأتي جاهزًا من ReceiptBuilder (في مشروع Core) كقائمة أسطر،
    /// وهذا الكلاس فقط "يرسم" هذه الأسطر.
    /// </summary>
    public static class ThermalPrinter
    {
        // آخر إيصال مطبوع (لزر إعادة الطباعة)
        private static List<ReceiptLine> lastReceipt;

        public static bool HasLastReceipt { get { return lastReceipt != null; } }

        public static void Print(List<ReceiptLine> lines, AppSettings settings, string jobName)
        {
            lastReceipt = lines;

            using (var doc = new PrintDocument())
            {
                doc.DocumentName = jobName;
                if (!string.IsNullOrWhiteSpace(settings.PrinterName))
                {
                    doc.PrinterSettings.PrinterName = settings.PrinterName;
                    if (!doc.PrinterSettings.IsValid)
                        throw new InvalidOperationException("الطابعة \"" + settings.PrinterName + "\" غير موجودة. اختر طابعة من الإعدادات.");
                }

                var layout = new ReceiptLayout(lines, settings.PaperWidthMm);
                try
                {
                    // ارتفاع الورقة = ارتفاع المحتوى، حتى لا تُهدر ورقة فارغة
                    int width = layout.PaperWidth;
                    int height = layout.MeasureHeight() + 40;
                    doc.DefaultPageSettings.PaperSize = new PaperSize("Receipt", width, height);
                    doc.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
                    doc.OriginAtMargins = false;

                    doc.PrintPage += (sender, e) =>
                    {
                        layout.Draw(e.Graphics);
                        e.HasMorePages = false;
                    };

                    if (settings.PrintPreview)
                    {
                        using (var preview = new PrintPreviewDialog())
                        {
                            preview.Document = doc;
                            preview.Width = 520;
                            preview.Height = 820;
                            preview.StartPosition = FormStartPosition.CenterScreen;
                            ((Form)preview).WindowState = FormWindowState.Normal;
                            preview.ShowDialog();
                        }
                    }
                    else
                    {
                        doc.PrintController = new StandardPrintController(); // بدون نافذة "جاري الطباعة"
                        doc.Print();
                    }
                }
                finally
                {
                    layout.Dispose();
                }
            }
        }

        public static void ReprintLast(AppSettings settings)
        {
            if (lastReceipt == null) throw new BusinessException("لا يوجد إيصال سابق لإعادة طباعته.");
            Print(lastReceipt, settings, "إعادة طباعة");
        }

        /// <summary>
        /// يرسم الإيصال كصورة بنفس شكل الطباعة (للتوثيق أو المعاينة بدون طابعة).
        /// scale: كم بكسل لكل 1/100 بوصة (3 = صورة واضحة بعرض حوالي 945 بكسل لورق 80 مم).
        /// </summary>
        public static Bitmap RenderToImage(List<ReceiptLine> lines, int paperWidthMm, float scale = 3f)
        {
            using (var layout = new ReceiptLayout(lines, paperWidthMm))
            {
                int width = (int)Math.Ceiling(layout.PaperWidth * scale);
                int height = (int)Math.Ceiling((layout.MeasureHeight() + 20) * scale);
                var bmp = new Bitmap(width, height);
                bmp.SetResolution(100, 100); // نفس وحدة القياس: 1 بكسل = 1/100 بوصة قبل التكبير
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);
                    g.PageUnit = GraphicsUnit.Pixel;
                    g.ScaleTransform(scale, scale);
                    layout.Draw(g);
                }
                return bmp;
            }
        }

        /// <summary>يحوّل نصًا إلى صورة QR.</summary>
        public static Image CreateQrImage(string text)
        {
            using (var generator = new QRCodeGenerator())
            using (QRCodeData data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M))
            {
                var png = new PngByteQRCode(data);
                byte[] bytes = png.GetGraphic(8);
                using (var stream = new MemoryStream(bytes))
                {
                    return new Bitmap(Image.FromStream(stream));
                }
            }
        }

        /// <summary>يحمّل صورة بدون قفل الملف.</summary>
        public static Image LoadImage(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            try
            {
                using (var stream = new MemoryStream(File.ReadAllBytes(path)))
                {
                    return new Bitmap(Image.FromStream(stream));
                }
            }
            catch
            {
                return null; // صورة تالفة: نطبع بدون شعار
            }
        }
    }

    /// <summary>
    /// يرتب أسطر الإيصال ويرسمها. الوحدات بـ 1/100 بوصة (وحدة الطباعة في ويندوز).
    /// نفس الكود يُستخدم للقياس (حساب الطول) وللرسم الفعلي.
    /// </summary>
    internal class ReceiptLayout : IDisposable
    {
        private readonly List<ReceiptLine> lines;
        private readonly Dictionary<ReceiptLine, Image> images = new Dictionary<ReceiptLine, Image>();
        private readonly Font normal, bold, title, big, totalFont;
        private readonly int margin;

        public int PaperWidth { get; private set; }

        public ReceiptLayout(List<ReceiptLine> lines, int paperWidthMm)
        {
            this.lines = lines;
            // 80 مم ≈ 315 (1/100 بوصة). المساحة القابلة للطباعة أقل قليلًا من عرض الورقة.
            PaperWidth = (int)Math.Round(paperWidthMm / 25.4 * 100);
            margin = paperWidthMm >= 80 ? 14 : 8;

            float scale = paperWidthMm >= 80 ? 1f : 0.8f;
            string font = UI.Theme.FontName;
            normal = new Font(font, 9 * scale);
            bold = new Font(font, 9 * scale, FontStyle.Bold);
            title = new Font(font, 12 * scale, FontStyle.Bold);
            big = new Font(font, 20 * scale, FontStyle.Bold);
            totalFont = new Font(font, 13 * scale, FontStyle.Bold);

            foreach (ReceiptLine line in lines)
            {
                if (line.Kind == ReceiptLineKind.Logo)
                    images[line] = ThermalPrinter.LoadImage(line.Text) ?? UI.Brand.CreateMonoLogo();
                if (line.Kind == ReceiptLineKind.Qr) images[line] = ThermalPrinter.CreateQrImage(line.Text);
            }
        }

        public int MeasureHeight()
        {
            using (var bmp = new Bitmap(1, 1))
            {
                bmp.SetResolution(100, 100); // 1 بكسل = 1/100 بوصة مثل وحدة الطابعة
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.PageUnit = GraphicsUnit.Pixel;
                    return (int)Math.Ceiling(Render(g, false));
                }
            }
        }

        public void Draw(Graphics g)
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Render(g, true);
        }

        /// <summary>يرسم (أو يقيس فقط) ويرجع الارتفاع الكلي.</summary>
        private float Render(Graphics g, bool draw)
        {
            float width = PaperWidth - margin * 2;
            float x = margin;
            float y = 10;

            var center = new StringFormat(StringFormatFlags.DirectionRightToLeft) { Alignment = StringAlignment.Center };
            var start = new StringFormat(StringFormatFlags.DirectionRightToLeft) { Alignment = StringAlignment.Near };
            var end = new StringFormat(StringFormatFlags.DirectionRightToLeft) { Alignment = StringAlignment.Far };
            // الأرقام في الإيصال بالإنجليزية دائمًا
            center.SetDigitSubstitution(0, StringDigitSubstitute.None);
            start.SetDigitSubstitution(0, StringDigitSubstitute.None);
            end.SetDigitSubstitution(0, StringDigitSubstitute.None);

            foreach (ReceiptLine line in lines)
            {
                switch (line.Kind)
                {
                    case ReceiptLineKind.Logo:
                    {
                        Image img = images[line];
                        if (img == null) break;
                        float h = 70;
                        float w = Math.Min(width, img.Width * h / img.Height);
                        if (draw) g.DrawImage(img, x + (width - w) / 2, y, w, h);
                        y += h + 6;
                        break;
                    }
                    case ReceiptLineKind.Title:
                        y += Text(g, draw, line.Text, title, x, y, width, center) + 4;
                        break;
                    case ReceiptLineKind.Center:
                        y += Text(g, draw, line.Text, normal, x, y, width, center) + 2;
                        break;
                    case ReceiptLineKind.Big:
                        y += Text(g, draw, line.Text, big, x, y, width, center) + 2;
                        break;
                    case ReceiptLineKind.BoxedBig:
                    {
                        float h = Text(g, false, line.Text, big, x, y + 4, width, center) + 8;
                        if (draw)
                        {
                            using (var pen = new Pen(Color.Black, 2)) g.DrawRectangle(pen, x + 10, y, width - 20, h);
                            Text(g, true, line.Text, big, x, y + 4, width, center);
                        }
                        y += h + 8;
                        break;
                    }
                    case ReceiptLineKind.KeyValue:
                    {
                        // العنوان في نصف السطر الأيمن، والقيمة في النصف الأيسر
                        float half = width / 2;
                        float h1 = Text(g, draw, line.Text, normal, x + half, y, half, start);
                        float h2 = Text(g, draw, line.Value, bold, x, y, half, end);
                        y += Math.Max(h1, h2) + 3;
                        break;
                    }
                    case ReceiptLineKind.Total:
                    {
                        float half = width / 2;
                        if (draw) g.DrawLine(Pens.Black, x, y, x + width, y);
                        y += 4;
                        float h1 = Text(g, draw, line.Text, totalFont, x + half, y, half, start);
                        float h2 = Text(g, draw, line.Value, totalFont, x, y, half, end);
                        y += Math.Max(h1, h2) + 4;
                        if (draw) g.DrawLine(Pens.Black, x, y, x + width, y);
                        y += 6;
                        break;
                    }
                    case ReceiptLineKind.Separator:
                        y += 4;
                        if (draw)
                        {
                            using (var pen = new Pen(Color.Black, 1) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash })
                                g.DrawLine(pen, x, y, x + width, y);
                        }
                        y += 6;
                        break;
                    case ReceiptLineKind.Qr:
                    {
                        Image img = images[line];
                        float size = Math.Min(110, width);
                        if (draw && img != null) g.DrawImage(img, x + (width - size) / 2, y + 4, size, size);
                        y += size + 10;
                        break;
                    }
                }
            }

            center.Dispose();
            start.Dispose();
            end.Dispose();
            return y + 10;
        }

        private static float Text(Graphics g, bool draw, string text, Font font, float x, float y, float width, StringFormat format)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            SizeF size = g.MeasureString(text, font, (int)width, format);
            if (draw) g.DrawString(text, font, Brushes.Black, new RectangleF(x, y, width, size.Height + 2), format);
            return size.Height;
        }

        public void Dispose()
        {
            foreach (Image img in images.Values) if (img != null) img.Dispose();
            normal.Dispose(); bold.Dispose(); title.Dispose(); big.Dispose(); totalFont.Dispose();
        }
    }
}
