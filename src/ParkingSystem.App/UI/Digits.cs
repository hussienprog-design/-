using System;
using System.Text;
using System.Windows.Forms;

namespace ParkingSystem.App.UI
{
    /// <summary>
    /// إظهار كل الأرقام بالإنجليزية (0123) بدل العربية (٠١٢٣).
    ///
    /// السبب: إعداد ويندوز "الأرقام الأصلية حسب السياق" يحوّل الأرقام اللي تأتي بعد نص عربي
    /// (أو في بداية سطر عربي) إلى أرقام عربية عند العرض فقط.
    /// الحل: نضع قبل كل رقم علامة غير مرئية (LRM - U+200E) فيعرضه ويندوز بالإنجليزية.
    /// البيانات المحفوظة لا تتغير، التغيير في العرض فقط.
    ///
    /// يُطبَّق تلقائيًا على كل النصوص والأزرار والجداول في كل النوافذ (من BaseForm).
    /// </summary>
    public static class Digits
    {
        public const char Lrm = '‎';

        /// <summary>يضيف العلامة غير المرئية قبل كل رقم (أو إشارة سالب قبل رقم). آمن للتكرار.</summary>
        public static string Latin(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            // أرقام مكتوبة بالعربية فعلًا (٠١٢) تتحول إلى إنجليزية
            if (HasArabicDigits(text))
            {
                var converted = new StringBuilder(text.Length);
                foreach (char ch in text)
                {
                    if (ch >= '\u0660' && ch <= '\u0669') converted.Append((char)('0' + (ch - '\u0660')));
                    else if (ch >= '\u06F0' && ch <= '\u06F9') converted.Append((char)('0' + (ch - '\u06F0')));
                    else converted.Append(ch);
                }
                text = converted.ToString();
            }

            StringBuilder sb = null;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool startsNumber =
                    (char.IsDigit(c) && !IsInsideNumber(text, i)) ||
                    ((c == '-' || c == '+' || c == '−') && i + 1 < text.Length && char.IsDigit(text[i + 1]) && !IsInsideNumber(text, i));

                if (startsNumber && (i == 0 || text[i - 1] != Lrm))
                {
                    if (sb == null) sb = new StringBuilder(text, 0, i, text.Length + 8);
                    sb.Append(Lrm);
                }
                if (sb != null) sb.Append(c);
            }
            return sb == null ? text : sb.ToString();
        }

        private static bool HasArabicDigits(string text)
        {
            foreach (char ch in text)
                if ((ch >= '\u0660' && ch <= '\u0669') || (ch >= '\u06F0' && ch <= '\u06F9')) return true;
            return false;
        }

        /// <summary>هل الحرف جزء من رقم بدأ قبله (مثل 2026/12/05 أو 1,240.50 أو 08:30)؟</summary>
        private static bool IsInsideNumber(string text, int i)
        {
            if (i == 0) return false;
            char prev = text[i - 1];
            if (char.IsDigit(prev)) return true;
            if ((prev == '.' || prev == ',' || prev == ':' || prev == '/' || prev == '-') && i >= 2 && char.IsDigit(text[i - 2]))
                return true;
            if ((prev == '-' || prev == '+' || prev == '−') && char.IsDigit(text[i])) return true; // الرقم بعد الإشارة
            return false;
        }

        /// <summary>يطبّق الأرقام الإنجليزية على عنصر وكل ما بداخله، وعلى أي عنصر يُضاف لاحقًا.</summary>
        public static void Apply(Control root)
        {
            Hook(root);
        }

        private static void Hook(Control c)
        {
            if (c is Label || c is ButtonBase)
            {
                FixText(c);
                c.TextChanged += (s, e) => FixText((Control)s);
            }
            else if (c is DataGridView)
            {
                ((DataGridView)c).CellFormatting += OnCellFormatting;
            }
            else if (c is ListBox)
            {
                ((ListBox)c).Format += (s, e) => { if (e.Value != null) e.Value = Latin(Convert.ToString(e.Value)); };
                ((ListBox)c).FormattingEnabled = true;
            }

            foreach (Control child in c.Controls) Hook(child);
            c.ControlAdded += (s, e) => Hook(e.Control);
        }

        private static void FixText(Control c)
        {
            string fixedText = Latin(c.Text);
            if (fixedText != c.Text) c.Text = fixedText;
        }

        private static void OnCellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.Value == null) return;
            string text = Convert.ToString(e.Value);
            string fixedText = Latin(text);
            if (fixedText != text)
            {
                e.Value = fixedText;
                e.FormattingApplied = true;
            }
        }
    }
}
