using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Services;

namespace LicenseManager.Forms
{
    /// <summary>
    /// الشاشة الرئيسية لإدارة الاشتراكات:
    /// أرقام سريعة (عملاء، ساري، قريب الانتهاء، منتهي، دخل الشهر)، جدول العملاء، وسجل تجديدات العميل المختار.
    /// </summary>
    public class ManagerMainForm : BaseForm
    {
        private readonly DataGridView gridCustomers, gridRenewals;
        private readonly TextBox txtSearch;
        private Label lblTotal, lblActive, lblSoon, lblExpired, lblIncome;
        private List<Customer> customers = new List<Customer>();
        private List<Customer> shown = new List<Customer>();
        private List<Renewal> renewals = new List<Renewal>();

        public ManagerMainForm()
        {
            Text = "إدارة اشتراكات العملاء - " + Brand.ProductName;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen.WorkingArea;
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1100, 680);
            Padding = new Padding(20, 14, 20, 10);

            var root = Ui.Table(1, 5);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));    // الرأس
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));   // الأرقام
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));    // الأزرار
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 62));     // العملاء
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 38));     // التجديدات
            Controls.Add(root);

            // ---------- الرأس ----------
            var header = Ui.Row();
            header.WrapContents = false;
            header.Controls.Add(new PictureBox { Image = Brand.CreateLogo(), Size = new Size(60, 60), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(4, 8, 8, 4) });
            var titles = Ui.Table(1, 2);
            titles.AutoSize = true;
            titles.Dock = DockStyle.None;
            titles.Controls.Add(Ui.Label("إدارة اشتراكات العملاء", 18, true), 0, 0);
            titles.Controls.Add(Ui.Label(Brand.ProductName + "  ·  للبائع فقط", 11, false, Theme.Muted), 0, 1);
            header.Controls.Add(titles);
            root.Controls.Add(header, 0, 0);

            // ---------- الأرقام ----------
            var kpis = Ui.Table(5, 1);
            for (int i = 0; i < 5; i++) kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            kpis.Controls.Add(Kpi("كل العملاء", Theme.Ink, out lblTotal), 0, 0);
            kpis.Controls.Add(Kpi("اشتراك ساري", Theme.Brand, out lblActive), 1, 0);
            kpis.Controls.Add(Kpi("ينتهي خلال " + LicenseKey.WarningDays + " أيام", Theme.Amber, out lblSoon), 2, 0);
            kpis.Controls.Add(Kpi("منتهي", Theme.Danger, out lblExpired), 3, 0);
            kpis.Controls.Add(Kpi("دخل هذا الشهر", Theme.Brand, out lblIncome), 4, 0);
            root.Controls.Add(kpis, 0, 1);

            // ---------- الأزرار ----------
            var tools = Ui.Row();
            tools.WrapContents = false;
            RoundButton btnRenew = Ui.Primary("تجديد الاشتراك", 12);
            btnRenew.Click += (s, e) => RenewSelected();
            RoundButton btnNew = Ui.Secondary("+ عميل جديد");
            btnNew.Click += (s, e) => EditCustomer(null);
            RoundButton btnEdit = Ui.Secondary("تعديل العميل");
            btnEdit.Click += (s, e) => { Customer c = Selected(); if (c != null) EditCustomer(c); };
            RoundButton btnKeys = Ui.Secondary("مفاتيح التوقيع");
            btnKeys.Click += (s, e) => { using (var f = new KeysForm(false)) f.ShowDialog(this); };
            txtSearch = Ui.TextBox(12);
            txtSearch.Dock = DockStyle.None;
            txtSearch.Width = 260;
            txtSearch.Margin = new Padding(16, 12, 4, 4);
            txtSearch.TextChanged += (s, e) => ApplyFilter();
            tools.Controls.Add(btnRenew);
            tools.Controls.Add(btnNew);
            tools.Controls.Add(btnEdit);
            tools.Controls.Add(btnKeys);
            tools.Controls.Add(Ui.Label("بحث:", 12, false, Theme.Muted));
            tools.Controls.Add(txtSearch);
            root.Controls.Add(tools, 0, 2);

            // ---------- العملاء ----------
            var customersCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            gridCustomers = Ui.Grid();
            gridCustomers.Columns.Add(Ui.Column("Name", "العميل", 130));
            gridCustomers.Columns.Add(Ui.Column("Phone", "الجوال", 90));
            gridCustomers.Columns.Add(Ui.Column("Location", "المكان", 90));
            gridCustomers.Columns.Add(Ui.Column("Machine", "رمز الجهاز", 120));
            gridCustomers.Columns.Add(Ui.Column("Expiry", "ينتهي في", 85));
            gridCustomers.Columns.Add(Ui.Column("Days", "متبقٍ", 55));
            gridCustomers.Columns.Add(Ui.Column("Price", "الشهري", 70));
            gridCustomers.Columns.Add(Ui.Column("Status", "الحالة", 75));
            gridCustomers.SelectionChanged += (s, e) => LoadRenewals();
            gridCustomers.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) RenewSelected(); };
            customersCard.Controls.Add(gridCustomers);
            root.Controls.Add(customersCard, 0, 3);

            // ---------- التجديدات ----------
            var renewCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(14) };
            var rt = Ui.Table(1, 2);
            rt.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rt.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            rt.Controls.Add(Ui.Label("سجل تجديدات العميل المختار (انقر مرتين لنسخ المفتاح ورسالة واتساب)", 12, true), 0, 0);
            gridRenewals = Ui.Grid();
            gridRenewals.Columns.Add(Ui.Column("Date", "تاريخ التجديد", 90));
            gridRenewals.Columns.Add(Ui.Column("Months", "الأشهر", 50));
            gridRenewals.Columns.Add(Ui.Column("From", "من", 80));
            gridRenewals.Columns.Add(Ui.Column("To", "إلى", 80));
            gridRenewals.Columns.Add(Ui.Column("Amount", "المبلغ", 70));
            gridRenewals.Columns.Add(Ui.Column("Notes", "ملاحظات", 140));
            gridRenewals.CellDoubleClick += (s, e) => ShowRenewalKey(e.RowIndex);
            rt.Controls.Add(gridRenewals, 0, 1);
            renewCard.Controls.Add(rt);
            root.Controls.Add(renewCard, 0, 4);

            Load += (s, e) => LoadCustomers();
        }

        private static Control Kpi(string caption, Color color, out Label value)
        {
            var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 8) };
            var t = Ui.Table(1, 2);
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
            t.Controls.Add(new Label { Dock = DockStyle.Fill, Text = caption, Font = Theme.Font(11), ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
            value = new Label { Dock = DockStyle.Fill, Text = "-", Font = Theme.Font(18, true), ForeColor = color, TextAlign = ContentAlignment.MiddleLeft };
            t.Controls.Add(value, 0, 1);
            card.Controls.Add(t);
            return card;
        }

        private void LoadCustomers()
        {
            int? selectedId = Selected() == null ? (int?)null : Selected().Id;
            Ui.Run(this, () =>
            {
                customers = ManagerData.GetCustomers();
                int active = 0, soon = 0, expired = 0;
                foreach (Customer c in customers)
                {
                    string st = c.StatusText;
                    if (st == "ساري") active++;
                    else if (st == "ينتهي قريبًا") { soon++; active++; }
                    else if (st == "منتهي") expired++;
                }
                lblTotal.Text = Count(customers.Count);
                lblActive.Text = Count(active);
                lblSoon.Text = Count(soon);
                lblExpired.Text = Count(expired);
                lblIncome.Text = Fmt.Money(ManagerData.IncomeThisMonth());
            });
            ApplyFilter();
            if (selectedId.HasValue)
            {
                int index = shown.FindIndex(c => c.Id == selectedId.Value);
                if (index >= 0) gridCustomers.CurrentCell = gridCustomers.Rows[index].Cells[0];
            }
        }

        /// <summary>الصفر بالأرقام العربية (٠) يشبه النقطة، فنكتب "لا يوجد" بدلًا منه.</summary>
        private static string Count(int n)
        {
            return n == 0 ? "لا يوجد" : n.ToString();
        }

        private void ApplyFilter()
        {
            string q = txtSearch.Text.Trim();
            shown = customers.FindAll(c => q.Length == 0
                || (c.Name ?? "").Contains(q) || (c.Phone ?? "").Contains(q)
                || (c.Location ?? "").Contains(q) || (c.MachineCode ?? "").Contains(q.ToUpperInvariant()));

            gridCustomers.Rows.Clear();
            foreach (Customer c in shown)
            {
                int i = gridCustomers.Rows.Add(c.Name, c.Phone, c.Location, c.MachineCode,
                    c.ExpiryDate.HasValue ? Fmt.Date(c.ExpiryDate.Value) : "-",
                    c.DaysLeft.HasValue ? Math.Max(0, c.DaysLeft.Value).ToString() : "-",
                    Fmt.Number(c.MonthlyPrice), c.StatusText);

                Color color = Theme.Muted;
                if (c.StatusText == "ساري") color = Theme.Brand;
                else if (c.StatusText == "ينتهي قريبًا") color = Theme.Amber;
                else if (c.StatusText == "منتهي") color = Theme.Danger;
                DataGridViewCell status = gridCustomers.Rows[i].Cells["Status"];
                status.Style.ForeColor = color;
                status.Style.Font = Theme.Font(12, true);
            }
            LoadRenewals();
        }

        private Customer Selected()
        {
            if (gridCustomers == null || gridCustomers.CurrentRow == null) return null;
            int index = gridCustomers.CurrentRow.Index;
            return index >= 0 && index < shown.Count ? shown[index] : null;
        }

        private void LoadRenewals()
        {
            gridRenewals.Rows.Clear();
            renewals = new List<Renewal>();
            Customer c = Selected();
            if (c == null) return;
            Ui.Run(this, () =>
            {
                renewals = ManagerData.GetRenewals(c.Id);
                foreach (Renewal r in renewals)
                {
                    gridRenewals.Rows.Add(Fmt.Date(r.CreatedAt), r.Months, Fmt.Date(r.FromDate), Fmt.Date(r.ToDate),
                                          Fmt.Number(r.Amount), r.Notes);
                }
            });
        }

        private void EditCustomer(Customer c)
        {
            using (var form = new CustomerForm(c))
            {
                if (form.ShowDialog(this) == DialogResult.OK) LoadCustomers();
            }
        }

        private void RenewSelected()
        {
            Customer c = Selected();
            if (c == null)
            {
                Ui.Warn(this, "اختر عميلًا من الجدول أولًا.");
                return;
            }
            if (!c.IsActive)
            {
                Ui.Warn(this, "هذا العميل موقوف. فعّله من \"تعديل العميل\" أولًا.");
                return;
            }
            using (var form = new RenewForm(c))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    LoadCustomers();
                    using (var result = new RenewResultForm(c, form.Result)) result.ShowDialog(this);
                }
            }
        }

        private void ShowRenewalKey(int rowIndex)
        {
            Customer c = Selected();
            if (c == null || rowIndex < 0 || rowIndex >= renewals.Count) return;
            using (var result = new RenewResultForm(c, renewals[rowIndex])) result.ShowDialog(this);
        }
    }
}
