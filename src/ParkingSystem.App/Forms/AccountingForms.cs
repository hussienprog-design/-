using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ParkingSystem.App.Printing;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Models;
using ParkingSystem.Core.Services;

namespace ParkingSystem.App.Forms
{
    /// <summary>
    /// المحاسبة والتقارير (للمدير): ملخص الإيرادات والمصروفات لأي فترة،
    /// حركة الصندوق، وسجل الورديات، مع التصدير إلى Excel.
    /// </summary>
    public class AccountingForm : BaseForm
    {
        private readonly AccountingService accounting = new AccountingService();
        private readonly DateTimePicker dtFrom, dtTo;
        private readonly Label lblIncome, lblTickets, lblSubs, lblExpenses, lblNet, lblCount, lblCashCard;
        private readonly DataGridView gridMoves, gridShifts;
        private readonly RoundButton btnMoves, btnShifts;
        private List<CashMovement> movements = new List<CashMovement>();
        private List<Shift> closedShifts = new List<Shift>();

        public AccountingForm()
        {
            Text = "المحاسبة والتقارير";
            SetFixedSize(1280, 700);
            Padding = new Padding(20);

            var root = Ui.Table(1, 4);
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // الفترة
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));     // الأرقام
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // التبويب
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));      // الجدول
            Controls.Add(root);

            // ---------- اختيار الفترة ----------
            var period = Ui.Row();
            period.Controls.Add(Ui.Label("المحاسبة", 20, true));
            AddPeriodButton(period, "اليوم", () => SetPeriod(DateTime.Today, DateTime.Today));
            AddPeriodButton(period, "أمس", () => SetPeriod(DateTime.Today.AddDays(-1), DateTime.Today.AddDays(-1)));
            AddPeriodButton(period, "آخر 7 أيام", () => SetPeriod(DateTime.Today.AddDays(-6), DateTime.Today));
            AddPeriodButton(period, "هذا الشهر", () => SetPeriod(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today));

            period.Controls.Add(Ui.Label("من", 12, false, Theme.Muted));
            dtFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 140, RightToLeft = RightToLeft.No, Font = Theme.Font(12), Margin = new Padding(4, 10, 4, 4) };
            period.Controls.Add(dtFrom);
            period.Controls.Add(Ui.Label("إلى", 12, false, Theme.Muted));
            dtTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 140, RightToLeft = RightToLeft.No, Font = Theme.Font(12), Margin = new Padding(4, 10, 4, 4) };
            period.Controls.Add(dtTo);

            RoundButton btnShow = Ui.Primary("عرض", 12);
            btnShow.Click += (s, e) => LoadData();
            period.Controls.Add(btnShow);

            RoundButton btnExpense = Ui.Button("+ تسجيل مصروف", Theme.Amber, Theme.Ink, 12);
            btnExpense.Click += (s, e) =>
            {
                using (var f = new ExpenseForm()) f.ShowDialog(this);
                LoadData();
            };
            period.Controls.Add(btnExpense);

            RoundButton btnExport = Ui.Secondary("تصدير Excel");
            btnExport.Click += (s, e) => Export();
            period.Controls.Add(btnExport);
            root.Controls.Add(period, 0, 0);

            // ---------- الأرقام ----------
            var kpis = Ui.Table(6, 1);
            for (int i = 0; i < 6; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6));
            kpis.Controls.Add(Kpi("إجمالي الإيرادات", Theme.Brand, out lblIncome), 0, 0);
            kpis.Controls.Add(Kpi("إيرادات التذاكر", Theme.Ink, out lblTickets), 1, 0);
            kpis.Controls.Add(Kpi("إيرادات الاشتراكات", Theme.Ink, out lblSubs), 2, 0);
            kpis.Controls.Add(Kpi("المصروفات", Theme.Danger, out lblExpenses), 3, 0);
            kpis.Controls.Add(Kpi("الصافي", Theme.Ink, out lblNet), 4, 0);
            kpis.Controls.Add(Kpi("عدد التذاكر", Theme.Ink, out lblCount), 5, 0);
            root.Controls.Add(kpis, 0, 1);

            // ---------- التبويب ----------
            var tabs = Ui.Row();
            btnMoves = Ui.Button("حركة الصندوق", Theme.Brand, Color.White, 12);
            btnMoves.Click += (s, e) => ShowTab(true);
            btnShifts = Ui.Button("سجل الورديات", Color.White, Theme.Ink, 12);
            btnShifts.Click += (s, e) => ShowTab(false);
            lblCashCard = Ui.Label("", 12, true, Theme.Muted);
            lblCashCard.Margin = new Padding(20, 16, 4, 4);
            tabs.Controls.Add(btnMoves);
            tabs.Controls.Add(btnShifts);
            tabs.Controls.Add(lblCashCard);
            root.Controls.Add(tabs, 0, 2);

            // ---------- الجداول ----------
            var gridCard = new CardPanel { Dock = DockStyle.Fill };
            gridMoves = Ui.Grid();
            gridMoves.Columns.Add(Ui.Column("Time", "الوقت", 90));
            gridMoves.Columns.Add(Ui.Column("Kind", "النوع", 60));
            gridMoves.Columns.Add(Ui.Column("Desc", "البيان", 220));
            gridMoves.Columns.Add(Ui.Column("Pay", "الدفع", 60));
            gridMoves.Columns.Add(Ui.Column("Amount", "المبلغ", 70));
            gridMoves.Columns.Add(Ui.Column("User", "الموظف", 90));

            gridShifts = Ui.Grid();
            gridShifts.Columns.Add(Ui.Column("User", "الموظف", 100));
            gridShifts.Columns.Add(Ui.Column("Start", "البداية", 110));
            gridShifts.Columns.Add(Ui.Column("End", "النهاية", 110));
            gridShifts.Columns.Add(Ui.Column("Expected", "المفروض", 70));
            gridShifts.Columns.Add(Ui.Column("Counted", "المعدود", 70));
            gridShifts.Columns.Add(Ui.Column("Diff", "الفرق", 70));
            gridShifts.Columns.Add(Ui.Column("Notes", "ملاحظات", 120));
            gridShifts.Visible = false;

            gridCard.Controls.Add(gridMoves);
            gridCard.Controls.Add(gridShifts);
            root.Controls.Add(gridCard, 0, 3);

            dtFrom.Value = DateTime.Today;
            dtTo.Value = DateTime.Today;
            Load += (s, e) => LoadData();
        }

        private static void AddPeriodButton(FlowLayoutPanel row, string text, Action action)
        {
            RoundButton b = Ui.Secondary(text, 11);
            b.Click += (s, e) => action();
            row.Controls.Add(b);
        }

        private static Control Kpi(string caption, Color color, out Label value)
        {
            var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 10) };
            var t = Ui.Table(1, 2);
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
            var cap = new Label { Dock = DockStyle.Fill, Text = caption, Font = Theme.Font(11), ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft };
            value = new Label { Dock = DockStyle.Fill, Text = "-", Font = Theme.Font(15, true), ForeColor = color, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            t.Controls.Add(cap, 0, 0);
            t.Controls.Add(value, 0, 1);
            card.Controls.Add(t);
            return card;
        }

        private void SetPeriod(DateTime from, DateTime to)
        {
            dtFrom.Value = from;
            dtTo.Value = to;
            LoadData();
        }

        private void ShowTab(bool moves)
        {
            gridMoves.Visible = moves;
            gridShifts.Visible = !moves;
            btnMoves.BackColor = moves ? Theme.Brand : Color.White;
            btnMoves.ForeColor = moves ? Color.White : Theme.Ink;
            btnShifts.BackColor = moves ? Color.White : Theme.Brand;
            btnShifts.ForeColor = moves ? Theme.Ink : Color.White;
            btnMoves.Invalidate();
            btnShifts.Invalidate();
        }

        private void LoadData()
        {
            DateTime from = dtFrom.Value.Date;
            DateTime to = dtTo.Value.Date.AddDays(1); // حتى نهاية يوم "إلى"
            if (to <= from)
            {
                Ui.Warn(this, "تاريخ البداية يجب أن يكون قبل تاريخ النهاية.");
                return;
            }

            Ui.Run(this, () =>
            {
                PeriodSummary sum = accounting.GetPeriodSummary(from, to);
                lblIncome.Text = Fmt.Money(sum.TotalIncome);
                lblTickets.Text = Fmt.Money(sum.TicketsIncome);
                lblSubs.Text = Fmt.Money(sum.SubscriptionsIncome);
                lblExpenses.Text = Fmt.Money(sum.Expenses);
                lblNet.Text = Fmt.Money(sum.Net);
                lblCount.Text = sum.TicketsCount.ToString();
                lblCashCard.Text = "نقدي: " + Fmt.Money(sum.CashIncome) + "     بطاقة: " + Fmt.Money(sum.CardIncome)
                                  + "     غير يمنية: " + sum.ForeignCount + " (" + Fmt.Money(sum.ForeignIncome) + ")";

                movements = accounting.GetMovements(from, to);
                gridMoves.Rows.Clear();
                foreach (CashMovement m in movements)
                {
                    int i = gridMoves.Rows.Add(Fmt.DateTimeText(m.Time), m.Kind, m.Description,
                                               PaymentMethods.ToArabic(m.PaymentMethod), Fmt.Number(m.Amount), m.UserName);
                    gridMoves.Rows[i].Cells["Amount"].Style.ForeColor = m.Amount < 0 ? Theme.Danger : Theme.Brand;
                }

                closedShifts = accounting.GetClosedShifts(from, to);
                gridShifts.Rows.Clear();
                foreach (Shift s in closedShifts)
                {
                    decimal diff = s.Difference ?? 0m;
                    int i = gridShifts.Rows.Add(s.UserFullName, Fmt.DateTimeText(s.StartTime),
                                                s.EndTime.HasValue ? Fmt.DateTimeText(s.EndTime.Value) : "",
                                                Fmt.Number(s.ExpectedCash ?? 0m), Fmt.Number(s.CountedCash ?? 0m),
                                                Fmt.Number(diff), s.Notes);
                    gridShifts.Rows[i].Cells["Diff"].Style.ForeColor = diff < 0 ? Theme.Danger : Theme.Ink;
                }
            });
        }

        private void Export()
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = "ملف Excel (CSV)|*.csv";
                dialog.FileName = (gridMoves.Visible ? "حركة_الصندوق_" : "الورديات_") + dtFrom.Value.ToString("yyyyMMdd") + ".csv";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                Ui.Run(this, () =>
                {
                    var rows = new List<string[]>();
                    if (gridMoves.Visible)
                    {
                        foreach (CashMovement m in movements)
                            rows.Add(new[] { Fmt.DateTimeText(m.Time), m.Kind, m.Description, PaymentMethods.ToArabic(m.PaymentMethod),
                                             m.Amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), m.UserName });
                        CsvExporter.Export(dialog.FileName, new[] { "الوقت", "النوع", "البيان", "الدفع", "المبلغ", "الموظف" }, rows);
                    }
                    else
                    {
                        foreach (Shift s in closedShifts)
                            rows.Add(new[] { s.UserFullName, Fmt.DateTimeText(s.StartTime), s.EndTime.HasValue ? Fmt.DateTimeText(s.EndTime.Value) : "",
                                             Fmt.Number(s.ExpectedCash ?? 0m), Fmt.Number(s.CountedCash ?? 0m), Fmt.Number(s.Difference ?? 0m), s.Notes });
                        CsvExporter.Export(dialog.FileName, new[] { "الموظف", "البداية", "النهاية", "المفروض", "المعدود", "الفرق", "ملاحظات" }, rows);
                    }
                    Ui.Info(this, "تم التصدير:\n" + dialog.FileName);
                });
            }
        }
    }

    /// <summary>تسجيل مصروف نقدي من الدرج (يُخصم من المفروض في الدرج عند إقفال الوردية).</summary>
    public class ExpenseForm : BaseForm
    {
        private readonly TextBox txtDescription;
        private readonly NumericUpDown numAmount;

        public ExpenseForm()
        {
            Text = "تسجيل مصروف";
            SetFixedSize(580, 300);
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill };
            Controls.Add(card);
            var stack = Ui.Table(1, 3);
            card.Controls.Add(stack);

            TableLayoutPanel f = Ui.FormGrid(140);
            txtDescription = Ui.TextBox();
            numAmount = Ui.Number(0, 1000000, 2);
            Ui.AddField(f, "البيان", txtDescription);
            Ui.AddField(f, "المبلغ (ر.ي)", numAmount);

            var buttons = Ui.Row();
            RoundButton btnSave = Ui.Primary("حفظ");
            btnSave.Click += (s, e) => Save();
            RoundButton btnCancel = Ui.Secondary("إلغاء");
            btnCancel.Click += (s, e) => Close();
            buttons.Controls.Add(btnSave);
            buttons.Controls.Add(btnCancel);
            AcceptButton = btnSave;

            stack.Controls.Add(Ui.Heading("مصروف نقدي من الدرج"), 0, 0);
            stack.Controls.Add(f, 0, 1);
            stack.Controls.Add(buttons, 0, 2);
            for (int i = 0; i < 3; i++) stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        private void Save()
        {
            if (Ui.Run(this, () => new AccountingService().AddExpense(txtDescription.Text, numAmount.Value)))
            {
                Ui.Info(this, "تم تسجيل المصروف.");
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }

    /// <summary>إقفال الوردية: مقارنة المفروض في الدرج بالمبلغ الفعلي ثم طباعة التقرير.</summary>
    public class ShiftCloseForm : BaseForm
    {
        private readonly AccountingService accounting = new AccountingService();
        private readonly NumericUpDown numCounted;
        private readonly TextBox txtNotes;
        private readonly Label lblDifference;
        private ShiftSummary summary;

        public ShiftCloseForm()
        {
            Text = "إقفال الوردية";
            SetFixedSize(580, 640);
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill, BorderColor = Theme.Brand };
            Controls.Add(card);
            var t = Ui.Table(2, 0);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            card.Controls.Add(t);

            Ui.Run(this, () => { summary = accounting.GetCurrentShiftSummary(); });
            if (summary == null)
            {
                Load += (s, e) => Close();
                return;
            }

            AddFull(t, Ui.Heading("إقفال الوردية"));
            AddFull(t, Ui.Label(summary.Shift.UserFullName + " - من " + Fmt.DateTimeText(summary.Shift.StartTime), 11, false, Theme.Muted));

            Ui.AddKeyValue(t, "عدد التذاكر").Text = summary.TicketsCount.ToString();
            Ui.AddKeyValue(t, "إيرادات نقدية").Text = Fmt.Money(summary.CashIncome);
            Ui.AddKeyValue(t, "إيرادات بطاقة").Text = Fmt.Money(summary.CardIncome);
            Ui.AddKeyValue(t, "مصروفات نقدية").Text = "- " + Fmt.Money(summary.CashExpenses);
            Label expected = Ui.AddKeyValue(t, "المفروض في الدرج", 15);
            expected.Text = Fmt.Money(summary.ExpectedCash);
            expected.ForeColor = Theme.Brand;

            AddFull(t, Ui.Label("المبلغ الفعلي بعد العدّ:", 12, false, Theme.Muted));
            numCounted = Ui.Number(0, 10000000, 2);
            numCounted.Font = Theme.Font(20, true);
            numCounted.Value = Math.Max(0, summary.ExpectedCash);
            numCounted.ValueChanged += (s, e) => UpdateDifference();
            AddFull(t, numCounted);

            lblDifference = new Label { Dock = DockStyle.Fill, Height = 44, Font = Theme.Font(14, true), TextAlign = ContentAlignment.MiddleCenter };
            AddFull(t, lblDifference);

            AddFull(t, Ui.Label("ملاحظات (اختياري):", 12, false, Theme.Muted));
            txtNotes = Ui.TextBox();
            AddFull(t, txtNotes);

            var buttons = Ui.Row();
            RoundButton btnClose = Ui.Primary("إقفال وطباعة التقرير");
            btnClose.Click += (s, e) => CloseShift();
            RoundButton btnCancel = Ui.Secondary("إلغاء");
            btnCancel.Click += (s, e) => Close();
            buttons.Controls.Add(btnClose);
            buttons.Controls.Add(btnCancel);
            AddFull(t, buttons);

            UpdateDifference();
        }

        private static void AddFull(TableLayoutPanel t, Control c)
        {
            int row = t.RowCount;
            t.RowCount = row + 1;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(c, 0, row);
            t.SetColumnSpan(c, 2);
        }

        private void UpdateDifference()
        {
            decimal diff = numCounted.Value - summary.ExpectedCash;
            if (diff == 0)
            {
                lblDifference.Text = "مطابق ✓";
                lblDifference.ForeColor = Theme.Brand;
                lblDifference.BackColor = Theme.BrandLight;
            }
            else
            {
                lblDifference.Text = (diff < 0 ? "عجز: " : "زيادة: ") + Fmt.Money(Math.Abs(diff));
                lblDifference.ForeColor = diff < 0 ? Theme.Danger : Theme.Ink;
                lblDifference.BackColor = diff < 0 ? Theme.DangerLight : Theme.Chip;
            }
        }

        private void CloseShift()
        {
            if (!Ui.Confirm(this, "إقفال الوردية الآن؟ بعدها سيتم تسجيل خروجك.")) return;

            ShiftSummary closed = null;
            if (!Ui.Run(this, () => { closed = accounting.CloseCurrentShift(numCounted.Value, txtNotes.Text.Trim()); })) return;

            try
            {
                ThermalPrinter.Print(ReceiptBuilder.ShiftReport(closed, Session.Settings), Session.Settings, "تقرير الوردية");
            }
            catch (Exception ex)
            {
                Ui.Warn(this, "تم إقفال الوردية، لكن تعذرت طباعة التقرير:\n" + ex.Message);
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /// <summary>
    /// الاشتراكات بأنواعها الثلاثة (كلها دخول وخروج بدون رسوم طوال المدة):
    ///   اشتراك شهري: يوقف في أي موقف فاضي.
    ///   إيجار موقف: موقف ثابت محجوز للعميل برقمه، ولا يُحسب من المواقف المتاحة.
    ///   تصريح: لزبون أو ضيف لمدة محددة (مجاني غالبًا).
    /// </summary>
    public class SubscriptionsForm : BaseForm
    {
        private readonly AccountingService accounting = new AccountingService();
        private readonly DataGridView grid;
        private readonly TextBox txtSearch;
        private readonly Label lblCount;
        private List<Subscription> allSubscriptions = new List<Subscription>();
        private readonly TextBox txtPlate, txtName, txtPhone, txtSpot, txtNotes;
        private readonly DateTimePicker dtStart;
        private readonly NumericUpDown numDuration, numPrice;
        private readonly ComboBox cmbUnit, cmbPayment;
        private readonly Label lblEnd, lblHeading, lblSpot;
        private readonly List<RoundButton> typeChips = new List<RoundButton>();
        private string selectedType = SubscriptionTypes.Monthly;

        public SubscriptionsForm()
        {
            Text = "الاشتراكات والإيجارات والتصاريح";
            SetFixedSize(1260, 720);
            Padding = new Padding(20);

            var root = Ui.Table(2, 1);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));  // الجدول
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 560)); // نموذج الإضافة
            Controls.Add(root);

            var listCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 14, 16, 10) };
            var list = Ui.Table(1, 3);
            list.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));   // البحث
            list.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // العدد والتلميح
            list.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // الجدول

            // شريط البحث بشكل كبسولة: يبحث في اللوحة والاسم والجوال والموقف والملاحظات والنوع
            var searchPill = new CardPanel
            {
                Dock = DockStyle.Fill,
                Radius = 200,
                BackColor = Theme.Field,
                BorderColor = Theme.Brand,
                Padding = new Padding(22, 0, 22, 0),
                Margin = new Padding(0, 0, 0, 6),
                Cursor = Cursors.IBeam
            };
            txtSearch = new TextBox
            {
                Font = Theme.Font(13),
                BackColor = Theme.Field,
                ForeColor = Theme.Ink,
                BorderStyle = BorderStyle.None
            };
#if NETCOREAPP
            txtSearch.PlaceholderText = "بحث: رقم اللوحة أو اسم العميل أو الجوال...";
#endif
            searchPill.Controls.Add(txtSearch);
            EventHandler placeSearch = (s, e) =>
            {
                txtSearch.Width = searchPill.ClientSize.Width - searchPill.Padding.Horizontal;
                txtSearch.Left = searchPill.Padding.Left;
                txtSearch.Top = (searchPill.ClientSize.Height - txtSearch.Height) / 2;
            };
            searchPill.Resize += placeSearch;
            placeSearch(null, EventArgs.Empty);
            searchPill.Click += (s, e) => txtSearch.Focus();
            txtSearch.TextChanged += (s, e) => FillGrid();
            txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { txtSearch.Clear(); e.SuppressKeyPress = true; }
            };
            list.Controls.Add(searchPill, 0, 0);

            lblCount = Ui.Label("", 11, false, Theme.Muted);
            lblCount.Margin = new Padding(4, 2, 4, 6);
            list.Controls.Add(lblCount, 0, 1);

            grid = Ui.Grid();
            grid.Columns.Add(Ui.Column("Type", "النوع", 95));
            grid.Columns.Add(Ui.Column("Plate", "اللوحة", 85));
            grid.Columns.Add(Ui.Column("Name", "العميل", 120));
            grid.Columns.Add(Ui.Column("To", "حتى", 90));
            grid.Columns.Add(Ui.Column("Status", "الحالة", 65));
            grid.Cursor = Cursors.Hand;
            // النقر على أي صف يعرض كل معلومات الاشتراك
            grid.CellClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                var sub = grid.Rows[e.RowIndex].Tag as Subscription;
                if (sub != null) ShowDetails(sub);
            };
            list.Controls.Add(grid, 0, 2);

            listCard.Controls.Add(list);
            root.Controls.Add(listCard, 0, 0);

            var formCard = new CardPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(22, 16, 22, 16) };
            var stack = Ui.Table(1, 4);
            stack.Dock = DockStyle.Top;
            stack.AutoSize = true;

            // نوع الاشتراك: كبسولات
            var chips = Ui.Row();
            chips.WrapContents = false;
            foreach (string type in SubscriptionTypes.All)
            {
                RoundButton chip = Ui.Button(SubscriptionTypes.ToArabic(type), Theme.Chip, Theme.Ink, 11);
                chip.Radius = 100;
                chip.Height = 40;
                chip.Width += 16;
                chip.Margin = new Padding(4, 2, 4, 8);
                chip.Tag = type;
                string value = type;
                chip.Click += (s, e) => SelectType(value);
                typeChips.Add(chip);
                chips.Controls.Add(chip);
            }

            lblHeading = Ui.Heading("اشتراك جديد");

            TableLayoutPanel f = Ui.FormGrid(140);
            txtPlate = Ui.TextBox(15);
            txtPlate.RightToLeft = RightToLeft.No;
            txtName = Ui.TextBox();
            txtPhone = Ui.TextBox();
            txtPhone.RightToLeft = RightToLeft.No;
            txtSpot = Ui.TextBox();
            txtSpot.RightToLeft = RightToLeft.No;
            dtStart = new DateTimePicker { Format = DateTimePickerFormat.Short, Font = Theme.Font(12), Dock = DockStyle.Fill, Margin = new Padding(4, 4, 4, 8), RightToLeft = RightToLeft.No };
            numDuration = Ui.Number(1, 365, 0);
            numDuration.Value = 1;
            cmbUnit = Ui.Combo("شهر", "يوم");
            var durationRow = Ui.Table(2, 1);
            durationRow.AutoSize = true;
            durationRow.Dock = DockStyle.Fill;
            durationRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            durationRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            durationRow.Controls.Add(numDuration, 0, 0);
            durationRow.Controls.Add(cmbUnit, 1, 0);
            lblEnd = Ui.Label("", 12, true);
            numPrice = Ui.Number(0, 1000000000m, 2);
            cmbPayment = Ui.Combo("نقدي", "بطاقة");
            txtNotes = Ui.TextBox();

            dtStart.ValueChanged += (s, e) => UpdateEnd();
            numDuration.ValueChanged += (s, e) => { UpdateEnd(); UpdatePrice(); };
            cmbUnit.SelectedIndexChanged += (s, e) => { UpdateEnd(); UpdatePrice(); };

            Ui.AddField(f, "رقم اللوحة", txtPlate);
            Ui.AddField(f, "اسم العميل", txtName);
            Ui.AddField(f, "الجوال", txtPhone);
            Ui.AddField(f, "رقم الموقف المؤجَّر", txtSpot);
            lblSpot = (Label)f.GetControlFromPosition(0, f.RowCount - 1);
            Ui.AddField(f, "تاريخ البداية", dtStart);
            Ui.AddField(f, "المدة", durationRow);
            Ui.AddField(f, "ينتهي في", lblEnd);
            Ui.AddField(f, "المبلغ (" + Fmt.Currency + ")", numPrice);
            Ui.AddField(f, "طريقة الدفع", cmbPayment);
            Ui.AddField(f, "ملاحظات", txtNotes);

            RoundButton btnSave = Ui.Primary("حفظ وطباعة الإيصال");
            btnSave.Click += (s, e) => Save();

            stack.Controls.Add(chips, 0, 0);
            stack.Controls.Add(lblHeading, 0, 1);
            stack.Controls.Add(f, 0, 2);
            stack.Controls.Add(btnSave, 0, 3);
            for (int i = 0; i < 4; i++) stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            formCard.Controls.Add(stack);
            root.Controls.Add(formCard, 1, 0);

            SelectType(SubscriptionTypes.Monthly);
            Load += (s, e) => LoadList();
        }

        private void SelectType(string type)
        {
            selectedType = type;
            foreach (RoundButton chip in typeChips)
            {
                bool selected = (string)chip.Tag == type;
                chip.BackColor = selected ? Theme.Brand : Theme.Chip;
                chip.ForeColor = selected ? Color.White : Theme.Ink;
                chip.Invalidate();
            }

            if (type == SubscriptionTypes.Rental) lblHeading.Text = "إيجار موقف ثابت";
            else if (type == SubscriptionTypes.Permit) lblHeading.Text = "تصريح دخول لزبون";
            else lblHeading.Text = "اشتراك شهري جديد";

            // رقم الموقف يخص الإيجار فقط
            txtSpot.Visible = type == SubscriptionTypes.Rental;
            lblSpot.Visible = txtSpot.Visible;

            // التصريح عادة لأيام، والاشتراك والإيجار بالأشهر
            cmbUnit.SelectedIndex = type == SubscriptionTypes.Permit ? 1 : 0;
            UpdateEnd();
            UpdatePrice();
        }

        private bool IsDays { get { return cmbUnit.SelectedIndex == 1; } }

        private DateTime EndDate()
        {
            int n = (int)numDuration.Value;
            DateTime start = dtStart.Value.Date;
            return IsDays ? start.AddDays(n - 1) : start.AddMonths(n).AddDays(-1);
        }

        private void UpdateEnd()
        {
            lblEnd.Text = Fmt.Date(EndDate());
        }

        /// <summary>السعر المقترح حسب النوع والمدة (يمكن تعديله يدويًا).</summary>
        private void UpdatePrice()
        {
            decimal monthly;
            if (selectedType == SubscriptionTypes.Rental) monthly = Session.Settings.RentalMonthlyPrice;
            else if (selectedType == SubscriptionTypes.Permit) monthly = 0m;
            else monthly = Session.Settings.SubscriptionMonthlyPrice;

            decimal price = IsDays ? PricingCalculator.Round(monthly / 30m * numDuration.Value) : monthly * numDuration.Value;
            numPrice.Value = Math.Min(numPrice.Maximum, Math.Max(numPrice.Minimum, price));
        }

        private void LoadList()
        {
            Ui.Run(this, () =>
            {
                allSubscriptions = accounting.GetSubscriptions();
                FillGrid();
            });
        }

        /// <summary>يعرض الاشتراكات المطابقة لنص البحث (بدون الرجوع لقاعدة البيانات).</summary>
        private void FillGrid()
        {
            string query = txtSearch.Text.Trim();
            string plateQuery = PlateHelper.Normalize(query);
            grid.Rows.Clear();
            int shown = 0;
            foreach (Subscription s in allSubscriptions)
            {
                if (!Matches(s, query, plateQuery)) continue;
                bool active = s.IsActiveOn(DateTime.Today);
                int i = grid.Rows.Add(SubscriptionTypes.ToArabic(s.SubscriptionType), s.PlateNumber, s.CustomerName,
                                      Fmt.Date(s.EndDate), StatusText(s));
                grid.Rows[i].Tag = s;
                grid.Rows[i].Cells["Status"].Style.ForeColor = active ? Theme.Brand : Theme.Muted;
                shown++;
            }

            lblCount.Text = query.Length == 0
                ? "العدد: " + allSubscriptions.Count + "   ·   انقر على أي صف لعرض التفاصيل"
                : "نتائج البحث: " + shown + " من " + allSubscriptions.Count;
        }

        private static bool Matches(Subscription s, string query, string plateQuery)
        {
            if (query.Length == 0) return true;
            // اللوحة تُقارن بعد توحيد شكلها، فـ "123abc" تطابق "123 ABC"
            if (plateQuery.Length > 0 && (s.PlateNumber ?? "").Contains(plateQuery)) return true;
            string q = WesternDigits(query).ToLowerInvariant();
            string[] fields = { s.PlateNumber, s.CustomerName, s.Phone, s.SpotNumber, s.Notes,
                                SubscriptionTypes.ToArabic(s.SubscriptionType) };
            foreach (string f in fields)
            {
                if (!string.IsNullOrEmpty(f) && f.ToLowerInvariant().Contains(q)) return true;
            }
            return false;
        }

        /// <summary>يحوّل الأرقام العربية (٠١٢) إلى إنجليزية (012) حتى يطابق البحث رقم الجوال.</summary>
        private static string WesternDigits(string text)
        {
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (c >= '\u0660' && c <= '\u0669') sb.Append((char)('0' + (c - '\u0660')));
                else if (c >= '\u06F0' && c <= '\u06F9') sb.Append((char)('0' + (c - '\u06F0')));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        internal static string StatusText(Subscription s)
        {
            if (s.IsActiveOn(DateTime.Today)) return "ساري";
            return s.StartDate.Date > DateTime.Today ? "لم يبدأ" : "منتهي";
        }

        private void ShowDetails(Subscription sub)
        {
            using (var details = new SubscriptionDetailsForm(sub))
            {
                details.ShowDialog(this);
                if (details.RenewRequested) PrepareRenewal(sub);
            }
        }

        /// <summary>يملأ النموذج ببيانات الاشتراك لتجديده من اليوم التالي لانتهائه (أو من اليوم إذا انتهى).</summary>
        private void PrepareRenewal(Subscription sub)
        {
            SelectType(sub.SubscriptionType);
            txtPlate.Text = sub.PlateNumber;
            txtName.Text = sub.CustomerName;
            txtPhone.Text = sub.Phone;
            txtSpot.Text = sub.SpotNumber;
            txtNotes.Text = sub.Notes;
            DateTime next = sub.EndDate.Date.AddDays(1);
            dtStart.Value = next > DateTime.Today ? next : DateTime.Today;
            numDuration.Value = 1;
            UpdateEnd();
            UpdatePrice();
            lblHeading.Text = "تجديد: " + sub.CustomerName;
            numPrice.Focus();
        }

        private void Save()
        {
            string method = cmbPayment.SelectedIndex == 1 ? PaymentMethods.Card : PaymentMethods.Cash;
            Subscription sub = null;
            if (!Ui.Run(this, () =>
                {
                    sub = accounting.AddSubscription(selectedType, txtPlate.Text, txtName.Text, txtPhone.Text,
                                                     dtStart.Value.Date, EndDate(), numPrice.Value, method,
                                                     txtSpot.Text, txtNotes.Text);
                }))
                return;

            try
            {
                ThermalPrinter.Print(ReceiptBuilder.SubscriptionReceipt(sub, Session.Settings), Session.Settings,
                                     SubscriptionTypes.ToArabic(sub.SubscriptionType) + " " + sub.Id);
            }
            catch (Exception ex)
            {
                Ui.Warn(this, "تم الحفظ، لكن تعذرت الطباعة:\n" + ex.Message);
            }

            Ui.Info(this, "تم حفظ " + SubscriptionTypes.ToArabic(sub.SubscriptionType) + " حتى " + Fmt.Date(sub.EndDate) + ".");
            txtPlate.Clear();
            txtName.Clear();
            txtPhone.Clear();
            txtSpot.Clear();
            txtNotes.Clear();
            LoadList();
        }
    }

    /// <summary>تفاصيل اشتراك واحد، مع إعادة طباعة الإيصال والتجديد.</summary>
    public class SubscriptionDetailsForm : BaseForm
    {
        private readonly Subscription sub;

        /// <summary>true إذا ضغط المستخدم "تجديد" (يملأ نموذج الإضافة ببياناته).</summary>
        public bool RenewRequested { get; private set; }

        public SubscriptionDetailsForm(Subscription subscription)
        {
            sub = subscription;
            Text = SubscriptionTypes.ToArabic(sub.SubscriptionType) + " - " + sub.PlateNumber;
            SetFixedSize(620, 720);
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 16) };
            Controls.Add(card);

            var stack = Ui.Table(1, 4);
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.Controls.Add(stack);

            bool active = sub.IsActiveOn(DateTime.Today);
            stack.Controls.Add(Ui.Heading(SubscriptionTypes.ToArabic(sub.SubscriptionType)), 0, 0);

            // اللوحة كبيرة مع الحالة بلونها
            var plate = new Label
            {
                Dock = DockStyle.Fill, Height = 56, Font = Theme.Font(22, true),
                BackColor = active ? Theme.BrandLight : Theme.Field,
                ForeColor = active ? Theme.BrandDark : Theme.Muted,
                TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(4, 4, 4, 10),
                Text = sub.PlateNumber + "   ·   " + SubscriptionsForm.StatusText(sub)
            };
            stack.Controls.Add(plate, 0, 1);

            var t = Ui.Table(2, 0);
            t.Dock = DockStyle.Top;          // الصفوف بارتفاعها الطبيعي بدون فراغات
            t.AutoSize = true;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Ui.AddKeyValue(t, "العميل", 12).Text = sub.CustomerName;
            Ui.AddKeyValue(t, "الجوال", 12).Text = Empty(sub.Phone);
            if (sub.SubscriptionType == SubscriptionTypes.Rental)
                Ui.AddKeyValue(t, "رقم الموقف", 12).Text = Empty(sub.SpotNumber);
            Ui.AddKeyValue(t, "من", 12).Text = Fmt.Date(sub.StartDate);
            Ui.AddKeyValue(t, "إلى", 12).Text = Fmt.Date(sub.EndDate);
            Ui.AddKeyValue(t, "المدة", 12).Text = ((sub.EndDate.Date - sub.StartDate.Date).Days + 1) + " يوم";
            Ui.AddKeyValue(t, "المتبقي", 12).Text = RemainingText();
            Ui.AddKeyValue(t, "المبلغ", 12).Text = Fmt.Money(sub.Amount);
            Ui.AddKeyValue(t, "طريقة الدفع", 12).Text = PaymentMethods.ToArabic(sub.PaymentMethod);
            Ui.AddKeyValue(t, "تاريخ التسجيل", 12).Text = Fmt.DateTimeText(sub.CreatedAt);
            Ui.AddKeyValue(t, "ملاحظات", 12).Text = Empty(sub.Notes);
            stack.Controls.Add(t, 0, 2);

            var buttons = Ui.Row();
            RoundButton btnRenew = Ui.Primary("تجديد");
            btnRenew.Click += (s, e) => { RenewRequested = true; Close(); };
            RoundButton btnPrint = Ui.Secondary("إعادة طباعة الإيصال");
            btnPrint.Click += (s, e) => Reprint();
            RoundButton btnClose = Ui.Secondary("إغلاق");
            btnClose.Click += (s, e) => Close();
            buttons.Controls.Add(btnRenew);
            buttons.Controls.Add(btnPrint);
            buttons.Controls.Add(btnClose);
            CancelButton = btnClose;
            stack.Controls.Add(buttons, 0, 3);
        }

        private static string Empty(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "-" : value;
        }

        private string RemainingText()
        {
            DateTime today = DateTime.Today;
            if (today > sub.EndDate.Date) return "انتهى منذ " + (today - sub.EndDate.Date).Days + " يوم";
            if (today < sub.StartDate.Date) return "يبدأ بعد " + (sub.StartDate.Date - today).Days + " يوم";
            return ((sub.EndDate.Date - today).Days + 1) + " يوم";
        }

        private void Reprint()
        {
            try
            {
                ThermalPrinter.Print(ReceiptBuilder.SubscriptionReceipt(sub, Session.Settings), Session.Settings,
                                     SubscriptionTypes.ToArabic(sub.SubscriptionType) + " " + sub.Id);
            }
            catch (Exception ex)
            {
                Ui.Warn(this, "تعذرت الطباعة:\n" + ex.Message);
            }
        }
    }
}
