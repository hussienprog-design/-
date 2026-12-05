using System;
using System.Drawing;
using System.Windows.Forms;
using ParkingSystem.Core.Services;

namespace ParkingSystem.App.UI
{
    /// <summary>
    /// دوال مختصرة لإنشاء عناصر الواجهة بنفس الشكل في كل الشاشات.
    ///
    /// ملاحظة عن الاتجاه (عربي): كل النوافذ RightToLeft = Yes، وفي هذا الوضع ويندوز يعكس المحاذاة:
    /// Left تعني "بداية السطر" (اليمين)، و Right تعني "نهاية السطر" (اليسار).
    /// </summary>
    public static class Ui
    {
        public static Label Label(string text, float size = 12, bool bold = false, Color? color = null)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = Theme.Font(size, bold),
                ForeColor = color ?? Theme.Ink,
                Margin = new Padding(4),
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        /// <summary>عنوان قسم داخل بطاقة.</summary>
        public static Label Heading(string text)
        {
            Label l = Label(text, 15, true);
            l.Margin = new Padding(4, 0, 4, 10);
            return l;
        }

        public static TextBox TextBox(float size = 13)
        {
            return new TextBox
            {
                Font = Theme.Font(size),
                BackColor = Theme.Field,
                ForeColor = Theme.Ink,
                BorderStyle = BorderStyle.FixedSingle,
                Dock = DockStyle.Fill,
                Margin = new Padding(4, 4, 4, 8)
            };
        }

        public static NumericUpDown Number(decimal min, decimal max, int decimals)
        {
            return new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                DecimalPlaces = decimals,
                Font = Theme.Font(13),
                BackColor = Theme.Field,
                Dock = DockStyle.Fill,
                Margin = new Padding(4, 4, 4, 8),
                ThousandsSeparator = true,
                RightToLeft = RightToLeft.No,             // حتى تظهر الأرقام بالإنجليزية
                TextAlign = HorizontalAlignment.Right
            };
        }

        public static ComboBox Combo(params string[] items)
        {
            var combo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = Theme.Font(13),
                BackColor = Theme.Field,
                Dock = DockStyle.Fill,
                Margin = new Padding(4, 4, 4, 8)
            };
            combo.Items.AddRange(items);
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
            return combo;
        }

        public static CheckBox Check(string text)
        {
            return new CheckBox
            {
                Text = text,
                AutoSize = true,
                Font = Theme.Font(12),
                ForeColor = Theme.Ink,
                Margin = new Padding(4, 6, 4, 6)
            };
        }

        /// <summary>زر أساسي (أخضر).</summary>
        public static RoundButton Primary(string text, float size = 13)
        {
            return Button(text, Theme.Brand, Color.White, size);
        }

        /// <summary>زر ثانوي (أبيض بإطار).</summary>
        public static RoundButton Secondary(string text, float size = 12)
        {
            RoundButton b = Button(text, Color.White, Theme.Ink, size);
            b.BorderLineColor = Theme.Border;
            return b;
        }

        public static RoundButton Button(string text, Color back, Color fore, float size = 13)
        {
            var b = new RoundButton
            {
                Text = text,
                BackColor = back,
                ForeColor = fore,
                Font = Theme.Font(size, true),
                Margin = new Padding(6),
                Padding = new Padding(16, 6, 16, 6)
            };
            Size textSize = TextRenderer.MeasureText(text, b.Font);
            b.Size = new Size(textSize.Width + 44, Math.Max(44, textSize.Height + 20));
            return b;
        }

        /// <summary>جدول لعرض البيانات بنفس الشكل في كل الشاشات.</summary>
        public static DataGridView Grid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                RightToLeft = RightToLeft.Yes,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Theme.Card,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Theme.Chip,
                RowHeadersVisible = false,
                EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 42,
                Font = Theme.Font(12)
            };
            grid.RowTemplate.Height = 40;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Field;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            grid.ColumnHeadersDefaultCellStyle.Font = Theme.Font(11, true);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Field;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.DefaultCellStyle.BackColor = Theme.Card;
            grid.DefaultCellStyle.ForeColor = Theme.Ink;
            grid.DefaultCellStyle.SelectionBackColor = Theme.BrandLight;
            grid.DefaultCellStyle.SelectionForeColor = Theme.Ink;
            grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            return grid;
        }

        public static DataGridViewTextBoxColumn Column(string name, string header, float weight = 100)
        {
            return new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }

        /// <summary>جدول تخطيط بعمود أو أكثر، يملأ المكان المتاح.</summary>
        public static TableLayoutPanel Table(int columns, int rows)
        {
            var t = new TableLayoutPanel
            {
                ColumnCount = columns,
                RowCount = rows,
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Padding = new Padding(0),
                RightToLeft = RightToLeft.Yes
            };
            return t;
        }

        /// <summary>صف أفقي من العناصر يبدأ من اليمين.</summary>
        public static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight, // مع RightToLeft = Yes يبدأ من اليمين
                RightToLeft = RightToLeft.Yes,
                WrapContents = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
        }

        /// <summary>
        /// "نموذج" من عمودين: عنوان الحقل يمين، والحقل يسار.
        /// الاستخدام: var form = Ui.FormGrid(); Ui.AddField(form, "الاسم", txtName);
        /// </summary>
        public static TableLayoutPanel FormGrid(int labelWidth = 200)
        {
            var t = new TableLayoutPanel
            {
                ColumnCount = 2,
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                RightToLeft = RightToLeft.Yes,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, labelWidth));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return t;
        }

        public static void AddField(TableLayoutPanel form, string caption, Control field)
        {
            int row = form.RowCount;
            form.RowCount = row + 1;
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label label = Label(caption, 12, false, Theme.Muted);
            label.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            form.Controls.Add(label, 0, row);

            if (field.Dock == DockStyle.None) field.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            form.Controls.Add(field, 1, row);
        }

        /// <summary>سطر في الإيصال: عنوان يمين وقيمة يسار. يرجع ملصق القيمة لتغييره لاحقًا.</summary>
        public static Label AddKeyValue(TableLayoutPanel table, string caption, float size = 13)
        {
            int row = table.RowCount;
            table.RowCount = row + 1;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label key = Label(caption, size, false, Theme.Muted);
            key.Dock = DockStyle.Fill;
            key.AutoSize = false;
            key.Height = (int)(size * 2.4);

            Label value = Label("-", size, true);
            value.Dock = DockStyle.Fill;
            value.AutoSize = false;
            value.Height = key.Height;
            value.TextAlign = ContentAlignment.MiddleRight; // في الوضع العربي = يسار

            table.Controls.Add(key, 0, row);
            table.Controls.Add(value, 1, row);
            return value;
        }

        // ---------------------- الرسائل ----------------------

        private const MessageBoxOptions Rtl = MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading;

        public static void Info(IWin32Window owner, string message)
        {
            MessageBox.Show(owner, Digits.Latin(message), "نظام الموقف", MessageBoxButtons.OK, MessageBoxIcon.Information,
                            MessageBoxDefaultButton.Button1, Rtl);
        }

        public static void Warn(IWin32Window owner, string message)
        {
            MessageBox.Show(owner, Digits.Latin(message), "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning,
                            MessageBoxDefaultButton.Button1, Rtl);
        }

        public static void Error(IWin32Window owner, string message)
        {
            MessageBox.Show(owner, Digits.Latin(message), "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error,
                            MessageBoxDefaultButton.Button1, Rtl);
        }

        public static bool Confirm(IWin32Window owner, string message)
        {
            return MessageBox.Show(owner, Digits.Latin(message), "تأكيد", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                                   MessageBoxDefaultButton.Button2, Rtl) == DialogResult.Yes;
        }

        /// <summary>
        /// ينفذ عملية ويعرض أي خطأ برسالة واضحة بدل أن يتوقف البرنامج.
        /// أخطاء العمل المتوقعة (BusinessException) تظهر كتنبيه، وغيرها كخطأ مع التفاصيل.
        /// </summary>
        public static bool Run(IWin32Window owner, Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (BusinessException ex)
            {
                Warn(owner, ex.Message);
            }
            catch (Exception ex)
            {
                Error(owner, "حدث خطأ غير متوقع:\n" + ex.Message);
            }
            return false;
        }
    }

    /// <summary>
    /// الأساس لكل النوافذ: اتجاه عربي، ألوان وخط موحد.
    /// كل النوافذ في البرنامج ترث من هذا الكلاس.
    /// </summary>
    public class BaseForm : Form
    {
        public BaseForm()
        {
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = false; // نرتب العناصر بأنفسنا من اليمين، بدون عكس النافذة كاملة
            BackColor = Theme.Background;
            ForeColor = Theme.Ink;
            Font = Theme.Font(12);
            StartPosition = FormStartPosition.CenterParent;
            // المقاسات مكتوبة لشاشة 96 DPI (تكبير 100%)، وويندوز يكبّرها تلقائيًا للشاشات الأعلى
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            KeyPreview = true;

            // أيقونة النظام في أعلى كل نافذة وفي شريط المهام
            try { Icon = Brand.CreateIcon() ?? Icon; } catch { /* نبقي الأيقونة الافتراضية */ }

            // كل الأرقام تظهر بالإنجليزية في كل عناصر النافذة
            Digits.Apply(this);
        }

        /// <summary>
        /// نافذة بمقاس ثابت: لا تُكبَّر ولا يُغيَّر حجمها، وكل الحقول ظاهرة من البداية.
        /// </summary>
        protected void SetFixedSize(int width, int height)
        {
            ClientSize = new Size(width, height);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
        }

        /// <summary>
        /// قبل ظهور النافذة:
        ///   1) إذا كان المحتوى أطول من النافذة (خط أكبر أو نص أطول من المتوقع) نطوّلها حتى يظهر كله.
        ///   2) إذا صارت أكبر من الشاشة نصغّرها لتظهر كاملة داخل الشاشة.
        /// </summary>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (WindowState != FormWindowState.Normal) return;

            if (FormBorderStyle == FormBorderStyle.FixedDialog)
            {
                for (int pass = 0; pass < 3; pass++)
                {
                    PerformLayout();
                    int missing = MissingHeight(this);
                    if (missing <= 0) break;
                    ClientSize = new Size(ClientSize.Width, ClientSize.Height + missing + 8);
                }
            }

            Rectangle area = Screen.FromControl(this).WorkingArea;
            if (Width > area.Width || Height > area.Height)
            {
                Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
                Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
            }
        }

        /// <summary>كم بكسل ناقص حتى يظهر كل محتوى النافذة (أكبر نقص في أي جدول تخطيط داخلها).</summary>
        private static int MissingHeight(Control parent)
        {
            int missing = 0;
            foreach (Control child in parent.Controls)
            {
                if (!child.Visible) continue;

                var table = child as TableLayoutPanel;
                if (table != null && !table.AutoScroll)
                {
                    Size preferred = table.GetPreferredSize(new Size(table.ClientSize.Width, 0));
                    missing = Math.Max(missing, preferred.Height - table.ClientSize.Height);
                }

                // عنصر يخرج من أسفل الحاوية اللي هو فيها
                if (child.Dock == DockStyle.None || child.Dock == DockStyle.Top)
                {
                    int overflow = child.Bottom + child.Margin.Bottom + parent.Padding.Bottom - parent.ClientSize.Height;
                    var scroll = parent as ScrollableControl;
                    if (scroll == null || !scroll.AutoScroll) missing = Math.Max(missing, overflow);
                }

                missing = Math.Max(missing, MissingHeight(child));
            }
            return missing;
        }
    }
}
