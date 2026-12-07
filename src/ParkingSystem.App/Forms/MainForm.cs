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
    /// الشاشة الرئيسية = شاشة البوابة (التصميم الثالث).
    ///
    /// طريقة العمل:
    ///   دخول: اكتب اللوحة واختر النوع ثم F1 (أو زر دخول) ← تُطبع تذكرة.
    ///   خروج: اكتب اللوحة أو امسح QR التذكرة ثم F2 أو Enter ← يظهر المبلغ ← نقدي / بطاقة ← تُطبع فاتورة.
    /// </summary>
    public class MainForm : BaseForm
    {
        private readonly ParkingService parking = new ParkingService();

        // الرأس
        private Label lblAvailable, lblClock, lblDate, lblUser;

        // منطقة الإدخال
        private TextBox txtPlate;
        private readonly List<RoundButton> typeButtons = new List<RoundButton>();
        private string selectedVehicleType = VehicleTypes.All[0];
        private string selectedCountry = PlateCountries.Yemen;
        private readonly List<RoundButton> countryButtons = new List<RoundButton>();
        private CardPanel countryNameBox;   // كبسولة صغيرة تظهر عند اختيار "أخرى"
        private TextBox txtCountryName;
        private DataGridView gridInside;

        // إيصال الخروج
        private Panel receiptContent;
        private Label receiptPlaceholder;
        private Label lblPlate, lblEntry, lblExit, lblDuration, lblHours, lblParkingFee, lblLostFee, lblTotal, lblNote;
        private CheckBox chkLost;
        private RoundButton btnCash, btnCard, btnFree;
        private NumericUpDown numPaid;      // المبلغ المستلم من العميل نقدًا
        private Label lblPaidCaption, lblChange;

        private Label lblStatus;
        private readonly Timer clockTimer = new Timer();

        // المركبة الجاري إخراجها
        private Ticket pendingTicket;
        private FeeResult pendingFee;

        /// <summary>true إذا ضغط المستخدم "تسجيل خروج" (للرجوع لشاشة الدخول).</summary>
        public bool LogoutRequested { get; private set; }

        public MainForm()
        {
            Text = Brand.ProductName + " - " + Session.Settings.BusinessName;

            // الشاشة الرئيسية تملأ الشاشة دائمًا: نضبط حجمها على مساحة الشاشة ثم نكبّرها
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.PrimaryScreen.WorkingArea;
            WindowState = FormWindowState.Maximized;
            Shown += (s, e) => { if (WindowState != FormWindowState.Maximized) WindowState = FormWindowState.Maximized; };
            MinimumSize = new Size(1150, 720);
            Padding = new Padding(20, 14, 20, 10);

            var root = Ui.Table(1, 4);
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));   // الرأس
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));   // القائمة
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // المحتوى
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));   // شريط الحالة
            Controls.Add(root);

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildMenu(), 0, 1);
            root.Controls.Add(BuildBody(), 0, 2);

            // شريط الحالة: آخر عملية يمين، وحقوق الملكية يسار
            var statusBar = Ui.Table(2, 1);
            statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lblStatus = Ui.Label("جاهز", 12, true, Theme.Muted);
            lblStatus.Dock = DockStyle.Fill;
            lblStatus.AutoSize = false;
            statusBar.Controls.Add(lblStatus, 0, 0);
            Label copyright = Ui.Label(Brand.Copyright, 10, false, Theme.Muted);
            copyright.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            statusBar.Controls.Add(copyright, 1, 0);
            root.Controls.Add(statusBar, 0, 3);

            clockTimer.Interval = 1000;
            clockTimer.Tick += (s, e) => OnClockTick();
            Load += (s, e) => { RefreshAll(); clockTimer.Start(); };
            Shown += (s, e) => txtPlate.Focus();
            FormClosed += (s, e) => clockTimer.Stop();
        }

        // =====================================================================
        // بناء الواجهة
        // =====================================================================

        private Control BuildHeader()
        {
            var header = Ui.Table(3, 1);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            // الشعار واسم المنشأة (يمين)
            var brand = Ui.Row();
            brand.WrapContents = false;
            // شعار العميل إذا رفعه من الإعدادات، وإلا شعار النظام
            Image logo = ThermalPrinter.LoadImage(Session.Settings.LogoPath) ?? Brand.CreateLogo();
            brand.Controls.Add(new PictureBox
            {
                Image = logo, Size = new Size(64, 64), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(4, 8, 4, 4)
            });
            var names = Ui.Table(1, 2);
            names.AutoSize = true;
            names.Dock = DockStyle.None;
            names.Margin = new Padding(8, 10, 4, 4);
            names.Controls.Add(Ui.Label(Session.Settings.BusinessName, 18, true), 0, 0);
            names.Controls.Add(Ui.Label(Session.Settings.GateName, 12, false, Theme.Muted), 0, 1);
            brand.Controls.Add(names);
            header.Controls.Add(brand, 0, 0);

            // تنبيه الفترة التجريبية (في المنتصف)
            // تنبيه الفترة التجريبية أو قرب انتهاء الاشتراك (في المنتصف)
            if (Session.License != null && Session.License.ShowWarning)
            {
                Label trial = Ui.Label(Session.License.Description, 12, true, Session.License.IsLicensed ? Theme.Amber : Theme.Danger);
                trial.Anchor = AnchorStyles.None;
                header.Controls.Add(trial, 1, 0);
            }

            // البطاقات الصغيرة (يسار)
            var tiles = Ui.Row();
            tiles.WrapContents = false;
            Label unusedCaption;
            tiles.Controls.Add(Tile(out lblAvailable, out unusedCaption, "موقف متاح", Theme.Brand));
            tiles.Controls.Add(Tile(out lblClock, out lblDate, "", Theme.Ink));
            Panel userTile = Tile(out lblUser, out unusedCaption, Roles.ToArabic(Session.CurrentUser.Role), Theme.Ink);
            userTile.Width = 210;
            lblUser.Font = Theme.Font(13, true); // الأسماء أطول من الأرقام
            tiles.Controls.Add(userTile);
            header.Controls.Add(tiles, 2, 0);
            return header;
        }

        /// <summary>بطاقة صغيرة: قيمة كبيرة وتحتها عنوان صغير.</summary>
        private static Panel Tile(out Label value, out Label captionLabel, string caption, Color valueColor)
        {
            var card = new CardPanel { Size = new Size(170, 76), Padding = new Padding(8, 6, 8, 6), Margin = new Padding(6, 4, 6, 4), Radius = 16 };
            var t = Ui.Table(1, 2);
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
            value = new Label
            {
                Dock = DockStyle.Fill, Font = Theme.Font(17, true), ForeColor = valueColor,
                TextAlign = ContentAlignment.MiddleCenter, Text = "-", AutoEllipsis = true
            };
            var cap = new Label
            {
                Dock = DockStyle.Fill, Font = Theme.Font(10), ForeColor = Theme.Muted,
                TextAlign = ContentAlignment.MiddleCenter, Text = caption
            };
            t.Controls.Add(value, 0, 0);
            t.Controls.Add(cap, 0, 1);
            card.Controls.Add(t);
            captionLabel = cap;
            return card;
        }

        private Control BuildMenu()
        {
            var menu = Ui.Row();
            menu.WrapContents = false;
            menu.AutoSize = false;
            menu.AutoScroll = true; // في الشاشات الصغيرة يظهر شريط تمرير بدل اختفاء الأزرار
            menu.Padding = new Padding(0, 6, 0, 0);

            AddMenuButton(menu, "الاشتراكات والتصاريح", () => OpenDialog(new SubscriptionsForm()));
            AddMenuButton(menu, "تسجيل مصروف", () => OpenDialog(new ExpenseForm()));
            AddMenuButton(menu, "إعادة طباعة F5", ReprintLast);
            if (Session.IsAdmin)
            {
                AddMenuButton(menu, "المحاسبة", () => OpenDialog(new AccountingForm()));
                AddMenuButton(menu, "المستخدمون", () => OpenDialog(new UsersForm()));
                AddMenuButton(menu, "الإعدادات", OpenSettings);
            }
            AddMenuButton(menu, "كلمة المرور", () => OpenDialog(new ChangePasswordForm(false)));
            AddMenuButton(menu, "إقفال الوردية", CloseShift);
            AddMenuButton(menu, "تسجيل خروج", Logout);
            return menu;
        }

        private void AddMenuButton(FlowLayoutPanel menu, string text, Action onClick)
        {
            RoundButton b = Ui.Secondary(text, 10.5f);
            b.Height = 42;
            b.Width -= 12;
            b.Margin = new Padding(4);
            b.TabStop = false; // حتى يبقى التركيز في خانة اللوحة
            b.Click += (s, e) => { onClick(); txtPlate.Focus(); };
            menu.Controls.Add(b);
        }

        private Control BuildBody()
        {
            var body = Ui.Table(2, 1);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));  // يمين: الإدخال والأزرار
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));  // يسار: إيصال الخروج

            // ---------- العمود الأيمن ----------
            var right = Ui.Table(1, 3);
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 244));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            right.Controls.Add(BuildPlateCard(), 0, 0);
            right.Controls.Add(BuildActionButtons(), 0, 1);
            right.Controls.Add(BuildInsideCard(), 0, 2);

            // ---------- العمود الأيسر ----------
            var left = Ui.Table(1, 2);
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            left.Controls.Add(BuildReceiptCard(), 0, 0);

            var help = new CardPanel { Dock = DockStyle.Fill, BackColor = Theme.Chip, Padding = new Padding(16, 10, 16, 10) };
            Label helpText = Ui.Label("اختصارات:  F1 أو Ctrl+1 دخول  ·  F2 أو Ctrl+2 خروج  ·  Enter بحث  ·  F5 إعادة طباعة  ·  Esc إلغاء", 11, false, Theme.Ink);
            helpText.Dock = DockStyle.Fill;
            helpText.AutoSize = false;
            help.Controls.Add(helpText);
            left.Controls.Add(help, 0, 1);

            body.Controls.Add(right, 0, 0);
            body.Controls.Add(left, 1, 0);
            return body;
        }

        private Control BuildPlateCard()
        {
            var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(22, 12, 22, 8) };
            var t = Ui.Table(1, 4);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            t.Controls.Add(Ui.Label("اكتب رقم اللوحة أو امسح رمز التذكرة", 13, true), 0, 0);

            // خانة اللوحة بشكل كبسولة: إطار دائري الأطراف وبداخله مربع نص بدون حدود
            var pill = new CardPanel
            {
                Dock = DockStyle.Fill,
                Radius = 200,                 // أكبر من نصف الارتفاع = أطراف دائرية كاملة
                BackColor = Theme.Field,
                BorderColor = Theme.Brand,
                Padding = new Padding(36, 0, 36, 0),
                Margin = new Padding(4, 4, 4, 6),
                Cursor = Cursors.IBeam
            };
            txtPlate = new TextBox
            {
                Font = Theme.Font(26, true),
                BackColor = Theme.Field,
                ForeColor = Theme.Ink,
                BorderStyle = BorderStyle.None,
                TextAlign = HorizontalAlignment.Center,
                RightToLeft = RightToLeft.No,     // أرقام اللوحة بالإنجليزية
                MaxLength = 20
            };
            pill.Controls.Add(txtPlate);
            // نوسّط مربع النص عموديًا داخل الكبسولة كلما تغير حجمها
            pill.Resize += (s, e) =>
            {
                txtPlate.Width = pill.ClientSize.Width - pill.Padding.Horizontal;
                txtPlate.Left = pill.Padding.Left;
                txtPlate.Top = (pill.ClientSize.Height - txtPlate.Height) / 2;
            };
            pill.Click += (s, e) => txtPlate.Focus();
            txtPlate.KeyDown += OnPlateKeyDown;
            t.Controls.Add(pill, 0, 1);

            var types = Ui.Row();
            types.Controls.Add(Ui.Label("نوع المركبة:", 12, false, Theme.Muted));
            types.WrapContents = false;
            foreach (string type in VehicleTypes.All)
            {
                // كل نوع = كبسولة، والمختار يكون أخضر
                RoundButton chip = Ui.Button(type, Theme.Chip, Theme.Ink, 11);
                chip.Radius = 100;            // أطراف دائرية كاملة
                chip.Height = 40;
                chip.Width += 12;
                chip.Margin = new Padding(5, 2, 5, 2);
                chip.TabStop = false;
                string value = type;
                chip.Click += (s, e) => SelectVehicleType(value);
                typeButtons.Add(chip);
                types.Controls.Add(chip);
            }
            SelectVehicleType(VehicleTypes.All[0]);
            t.Controls.Add(types, 0, 2);

            // بلد اللوحة: يمنية مختارة دائمًا، والموظف يغيّرها فقط للوحات الأجنبية
            var countries = Ui.Row();
            countries.Controls.Add(Ui.Label("بلد اللوحة:", 12, false, Theme.Muted));
            countries.WrapContents = false;
            foreach (string code in PlateCountries.All)
            {
                RoundButton chip = Ui.Button(PlateCountries.ToArabic(code), Theme.Chip, Theme.Ink, 11);
                chip.Radius = 100;
                chip.Height = 40;
                chip.Width += 12;
                chip.Margin = new Padding(5, 2, 5, 2);
                chip.TabStop = false;
                chip.Tag = code;
                string value = code;
                chip.Click += (s, e) => SelectCountry(value);
                countryButtons.Add(chip);
                countries.Controls.Add(chip);
            }

            // مربع اسم البلد: يظهر فقط مع "أخرى"
            countryNameBox = new CardPanel
            {
                Radius = 100,
                BackColor = Theme.Field,
                BorderColor = Theme.Brand,
                Size = new Size(190, 40),
                Padding = new Padding(14, 0, 14, 0),
                Margin = new Padding(5, 2, 5, 2),
                Visible = false,
                Cursor = Cursors.IBeam
            };
            txtCountryName = new TextBox
            {
                Font = Theme.Font(11, true),
                BackColor = Theme.Field,
                ForeColor = Theme.Ink,
                BorderStyle = BorderStyle.None,
                TextAlign = HorizontalAlignment.Center,
                MaxLength = PlateCountries.MaxNameLength
            };
#if NETCOREAPP
            txtCountryName.PlaceholderText = "اكتب اسم البلد";
#endif
            countryNameBox.Controls.Add(txtCountryName);
            // نوسّط مربع النص داخل الكبسولة (الآن، وكلما تغير حجمها)
            EventHandler placeName = (s, e) =>
            {
                txtCountryName.Width = countryNameBox.ClientSize.Width - countryNameBox.Padding.Horizontal;
                txtCountryName.Left = countryNameBox.Padding.Left;
                txtCountryName.Top = (countryNameBox.ClientSize.Height - txtCountryName.Height) / 2;
            };
            countryNameBox.Resize += placeName;
            countryNameBox.VisibleChanged += placeName;
            placeName(null, EventArgs.Empty);
            countryNameBox.Click += (s, e) => txtCountryName.Focus();
            // Enter في مربع البلد يرجع المؤشر لخانة اللوحة
            txtCountryName.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                txtPlate.Focus();
            };
            countries.Controls.Add(countryNameBox);

            SelectCountry(PlateCountries.Yemen);
            t.Controls.Add(countries, 0, 3);

            card.Controls.Add(t);
            return card;
        }

        private void SelectVehicleType(string type)
        {
            selectedVehicleType = type;
            foreach (RoundButton chip in typeButtons)
            {
                bool selected = chip.Text == type;
                chip.BackColor = selected ? Theme.Brand : Theme.Chip;
                chip.ForeColor = selected ? Color.White : Theme.Ink;
                chip.Invalidate();
            }
            if (txtPlate != null) txtPlate.Focus();
        }

        private void SelectCountry(string code)
        {
            SelectCountry(code, null);
        }

        /// <param name="otherName">اسم البلد المعروض في المربع عند "أخرى" (مثلًا عند فتح تذكرة للخروج).</param>
        private void SelectCountry(string code, string otherName)
        {
            selectedCountry = PlateCountries.Normalize(code);
            foreach (RoundButton chip in countryButtons)
            {
                bool selected = (string)chip.Tag == selectedCountry;
                chip.BackColor = selected ? Theme.Brand : Theme.Chip;
                chip.ForeColor = selected ? Color.White : Theme.Ink;
                chip.Invalidate();
            }

            bool other = selectedCountry == PlateCountries.Other;
            if (countryNameBox != null)
            {
                countryNameBox.Visible = other;
                if (!other) txtCountryName.Clear();
                else if (otherName != null) txtCountryName.Text = otherName;
            }

            // مع "أخرى" ينتقل المؤشر لمربع اسم البلد مباشرة
            if (other && otherName == null && txtCountryName != null) txtCountryName.Focus();
            else if (txtPlate != null) txtPlate.Focus();
        }

        private string SelectedCountryName()
        {
            return selectedCountry == PlateCountries.Other ? txtCountryName.Text : null;
        }

        private Control BuildActionButtons()
        {
            var t = Ui.Table(2, 1);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            RoundButton btnEntry = Ui.Button("دخول", Theme.Brand, Color.White, 26);
            btnEntry.SubText = "F1 أو Ctrl+1 - يطبع تذكرة";
            btnEntry.SubFont = Theme.Font(12);
            btnEntry.Radius = 22;
            btnEntry.Dock = DockStyle.Fill;
            btnEntry.TabStop = false;
            btnEntry.Click += (s, e) => RegisterEntry();

            RoundButton btnExit = Ui.Button("خروج", Theme.Amber, Theme.Ink, 26);
            btnExit.SubText = "F2 أو Ctrl+2 - يحسب المبلغ";
            btnExit.SubFont = Theme.Font(12);
            btnExit.Radius = 22;
            btnExit.Dock = DockStyle.Fill;
            btnExit.TabStop = false;
            btnExit.Click += (s, e) => LookupExit(txtPlate.Text);

            t.Controls.Add(btnEntry, 0, 0);
            t.Controls.Add(btnExit, 1, 0);
            return t;
        }

        private Control BuildInsideCard()
        {
            var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 14) };
            var t = Ui.Table(1, 2);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var top = Ui.Table(2, 1);
            top.AutoSize = true;
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.Controls.Add(Ui.Label("المركبات داخل الموقف (انقر مرتين للإخراج)", 13, true), 0, 0);
            if (Session.IsAdmin)
            {
                RoundButton btnCancel = Ui.Secondary("إلغاء تذكرة", 10);
                btnCancel.TabStop = false;
                btnCancel.Click += (s, e) => CancelSelectedTicket();
                top.Controls.Add(btnCancel, 1, 0);
            }
            t.Controls.Add(top, 0, 0);

            gridInside = Ui.Grid();
            gridInside.Columns.Add(Ui.Column("Id", "التذكرة", 60));
            gridInside.Columns.Add(Ui.Column("Plate", "اللوحة", 110));
            gridInside.Columns.Add(Ui.Column("Country", "البلد", 70));
            gridInside.Columns.Add(Ui.Column("Type", "النوع", 90));
            gridInside.Columns.Add(Ui.Column("Entry", "وقت الدخول", 90));
            gridInside.Columns.Add(Ui.Column("Duration", "المدة", 110));
            gridInside.Columns.Add(Ui.Column("Fee", "المبلغ حتى الآن", 90));
            gridInside.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) LookupExit("#" + gridInside.Rows[e.RowIndex].Cells["Id"].Value);
            };
            t.Controls.Add(gridInside, 0, 1);

            card.Controls.Add(t);
            return card;
        }

        private Control BuildReceiptCard()
        {
            var card = new CardPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(22, 18, 22, 18),
                BorderColor = Theme.Border, DashedBorder = true
            };

            receiptPlaceholder = new Label
            {
                Dock = DockStyle.Fill,
                Text = "إيصال الخروج\n\nاكتب رقم اللوحة أو امسح رمز التذكرة\nثم اضغط F2 أو Enter",
                Font = Theme.Font(14),
                ForeColor = Theme.Muted,
                TextAlign = ContentAlignment.MiddleCenter
            };

            receiptContent = new Panel { Dock = DockStyle.Fill, Visible = false };
            var t = Ui.Table(2, 0);
            t.AutoScroll = true;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            AddFullRow(t, Ui.Heading("إيصال الخروج"));

            lblPlate = new Label
            {
                Dock = DockStyle.Fill, Height = 56, Font = Theme.Font(22, true), BackColor = Theme.Field,
                TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(4, 2, 4, 8)
            };
            AddFullRow(t, lblPlate);

            lblEntry = Ui.AddKeyValue(t, "الدخول", 12);
            lblExit = Ui.AddKeyValue(t, "الخروج", 12);
            lblDuration = Ui.AddKeyValue(t, "المدة", 12);
            lblHours = Ui.AddKeyValue(t, "الساعات المحتسبة", 12);
            lblParkingFee = Ui.AddKeyValue(t, "رسوم الوقوف", 12);
            lblLostFee = Ui.AddKeyValue(t, "غرامة فقدان التذكرة", 12);

            lblNote = Ui.Label("", 12, true, Theme.Brand);
            AddFullRow(t, lblNote);

            chkLost = Ui.Check("التذكرة مفقودة (تُضاف الغرامة)");
            chkLost.CheckedChanged += (s, e) => RecalculatePending();
            AddFullRow(t, chkLost);

            // سطر الإجمالي
            Label totalCaption = Ui.Label("الإجمالي", 16, true);
            totalCaption.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            lblTotal = new Label
            {
                Dock = DockStyle.Fill, Height = 54, Font = Theme.Font(24, true), ForeColor = Theme.Brand,
                TextAlign = ContentAlignment.MiddleRight
            };
            int row = t.RowCount;
            t.RowCount = row + 1;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(totalCaption, 0, row);
            t.Controls.Add(lblTotal, 1, row);

            // المبلغ المستلم والباقي (للدفع النقدي)
            lblPaidCaption = Ui.Label("المبلغ المستلم من العميل", 13, true, Theme.Ink);
            lblPaidCaption.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            numPaid = Ui.Number(0, 1000000000m, 2);
            numPaid.Font = Theme.Font(20, true);
            numPaid.ValueChanged += (s, e) => UpdateChange();
            numPaid.KeyUp += (s, e) => UpdateChange();   // يحدّث الباقي أثناء الكتابة
            numPaid.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CompleteExit(PaymentMethods.Cash); }
            };
            row = t.RowCount;
            t.RowCount = row + 1;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(lblPaidCaption, 0, row);
            t.Controls.Add(numPaid, 1, row);

            lblChange = new Label
            {
                Dock = DockStyle.Fill, Height = 46, Font = Theme.Font(15, true),
                TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(4, 2, 4, 6)
            };
            AddFullRow(t, lblChange);

            // أزرار الدفع
            btnCash = Ui.Button("دفع نقدي (Enter)", Theme.Ink, Color.White, 14);
            btnCash.Dock = DockStyle.Fill;
            btnCash.Height = 52;
            btnCash.Click += (s, e) => CompleteExit(PaymentMethods.Cash);

            btnCard = Ui.Secondary("دفع بالبطاقة", 14);
            btnCard.Dock = DockStyle.Fill;
            btnCard.Height = 52;
            btnCard.Click += (s, e) => CompleteExit(PaymentMethods.Card);

            row = t.RowCount;
            t.RowCount = row + 1;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(btnCash, 0, row);
            t.Controls.Add(btnCard, 1, row);

            btnFree = Ui.Primary("تأكيد الخروج (بدون رسوم)", 14);
            btnFree.Dock = DockStyle.Fill;
            btnFree.Height = 52;
            btnFree.Click += (s, e) => CompleteExit(PaymentMethods.Free);
            AddFullRow(t, btnFree);

            RoundButton btnCancel = Ui.Secondary("إلغاء (Esc)", 11);
            btnCancel.Anchor = AnchorStyles.None;
            btnCancel.Click += (s, e) => ClearPending();
            AddFullRow(t, btnCancel);

            receiptContent.Controls.Add(t);
            card.Controls.Add(receiptContent);
            card.Controls.Add(receiptPlaceholder);
            return card;
        }

        private static void AddFullRow(TableLayoutPanel t, Control c)
        {
            int row = t.RowCount;
            t.RowCount = row + 1;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(c, 0, row);
            t.SetColumnSpan(c, 2);
        }

        // =====================================================================
        // لوحة المفاتيح
        // =====================================================================

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                // في كثير من اللابتوبات أزرار F تتحكم بالصوت والإضاءة (وتحتاج Fn)،
                // لذلك نوفر بديلًا: Ctrl+1 للدخول و Ctrl+2 للخروج
                case Keys.F1:
                case Keys.Control | Keys.D1:
                case Keys.Control | Keys.NumPad1:
                    RegisterEntry(); return true;
                case Keys.F2:
                case Keys.Control | Keys.D2:
                case Keys.Control | Keys.NumPad2:
                    LookupExit(txtPlate.Text); return true;
                case Keys.F5: ReprintLast(); return true;
                case Keys.Escape: ClearPending(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>
        /// Enter في خانة اللوحة:
        ///   - إذا كانت المركبة داخل الموقف (أو تم مسح QR التذكرة) ← نعرض إيصال الخروج.
        ///   - إذا كان إيصال خروج معروضًا بمبلغ صفر ← نؤكد الخروج.
        ///   - غير ذلك ← نذكّر المستخدم بالضغط على F1 للدخول (حتى لا يُسجَّل دخول بالخطأ).
        /// </summary>
        private void OnPlateKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;

            string text = txtPlate.Text.Trim();
            if (text.Length == 0) return;

            int ticketId;
            if (TicketCode.TryParse(text, out ticketId) || IsVehicleInside(text))
            {
                LookupExit(text);
            }
            else
            {
                SetStatus("المركبة غير موجودة داخل الموقف. اضغط F1 (أو Ctrl+1) لتسجيل الدخول.", false);
            }
        }

        private bool IsVehicleInside(string plate)
        {
            string normalized = PlateHelper.Normalize(plate);
            foreach (DataGridViewRow row in gridInside.Rows)
            {
                if ((string)row.Cells["Plate"].Value == normalized) return true;
            }
            return false;
        }

        // =====================================================================
        // العمليات
        // =====================================================================

        private string SelectedVehicleType()
        {
            return selectedVehicleType;
        }

        private void RegisterEntry()
        {
            Ticket ticket = null;
            bool ok = Ui.Run(this, () => { ticket = parking.RegisterEntry(txtPlate.Text, SelectedVehicleType(), selectedCountry, SelectedCountryName()); });
            if (!ok) { txtPlate.SelectAll(); txtPlate.Focus(); return; }

            SetStatus("تم تسجيل دخول " + ticket.PlateDisplay + " - تذكرة #" + ticket.Id, true);
            if (Session.Settings.AutoPrintEntry)
                PrintSafely(ReceiptBuilder.EntryTicket(ticket, Session.Settings), "تذكرة دخول " + ticket.Id);

            txtPlate.Clear();
            SelectVehicleType(VehicleTypes.All[0]);
            SelectCountry(PlateCountries.Yemen);
            RefreshAll();
            txtPlate.Focus();
        }

        private void LookupExit(string input)
        {
            Ticket ticket = null;
            if (!Ui.Run(this, () => { ticket = parking.FindVehicleInside(input, selectedCountry); })) { txtPlate.Focus(); return; }

            pendingTicket = ticket;
            chkLost.Checked = false; // يعيد الحساب تلقائيًا
            RecalculatePending();
            if (pendingFee == null) return;

            receiptPlaceholder.Visible = false;
            receiptContent.Visible = true;
            txtPlate.Text = ticket.PlateNumber;
            txtPlate.SelectAll();
            SelectCountry(ticket.PlateCountry, ticket.PlateCountryName ?? "");

            if (pendingFee.Total > 0)
            {
                // المؤشر في خانة المبلغ المستلم: يكتب الكاشير المبلغ ثم Enter
                numPaid.Focus();
                numPaid.Select(0, numPaid.Text.Length);
            }
            else btnFree.Focus();
        }

        private void RecalculatePending()
        {
            if (pendingTicket == null) return;

            FeeResult fee = null;
            if (!Ui.Run(this, () => { fee = parking.CalculateFee(pendingTicket, DateTime.Now, chkLost.Checked); })) return;
            pendingFee = fee;

            lblPlate.Text = pendingTicket.PlateDisplay;
            lblEntry.Text = Fmt.DateTimeText(pendingTicket.EntryTime);
            lblExit.Text = Fmt.DateTimeText(fee.ExitTime);
            lblDuration.Text = fee.DurationText;
            lblHours.Text = fee.BilledHours.ToString();
            lblParkingFee.Text = Fmt.Money(fee.ParkingFee);
            lblLostFee.Text = Fmt.Money(fee.LostTicketFee);
            lblTotal.Text = Fmt.Money(fee.Total);

            if (fee.IsSubscriber) lblNote.Text = SubscriptionTypes.HolderText(fee.SubscriptionType);
            else if (fee.WithinGracePeriod) lblNote.Text = "ضمن فترة السماح - لا توجد رسوم";
            else lblNote.Text = "";

            chkLost.Enabled = !fee.IsSubscriber;
            bool needsPayment = fee.Total > 0;
            btnCash.Visible = needsPayment;
            btnCard.Visible = needsPayment;
            btnFree.Visible = !needsPayment;
            lblPaidCaption.Visible = needsPayment;
            numPaid.Visible = needsPayment;
            lblChange.Visible = needsPayment;
            numPaid.Value = 0;
            UpdateChange();
        }

        private void CompleteExit(string paymentMethod)
        {
            if (pendingTicket == null || pendingFee == null) return;

            // الدفع النقدي: المبلغ المستلم لازم يغطي المطلوب. صفر = دفع المبلغ بالضبط.
            decimal? cashPaid = null;
            if (paymentMethod == PaymentMethods.Cash && pendingFee.Total > 0)
            {
                decimal paid = PaidAmount();
                if (paid > 0 && paid < pendingFee.Total)
                {
                    Ui.Warn(this, "المبلغ المستلم أقل من المطلوب.\nالمطلوب: " + Fmt.Money(pendingFee.Total) +
                                  "\nالمستلم: " + Fmt.Money(paid));
                    numPaid.Focus();
                    return;
                }
                cashPaid = paid > 0 ? paid : pendingFee.Total;
            }

            Ticket closed = null;
            Ticket ticket = pendingTicket;
            FeeResult fee = pendingFee;
            bool lost = chkLost.Checked;
            if (!Ui.Run(this, () => { closed = parking.CompleteExit(ticket, fee, paymentMethod, lost); })) return;

            string status = "تم خروج " + closed.PlateDisplay + " - " + Fmt.Money(fee.Total) + " (" + PaymentMethods.ToArabic(closed.PaymentMethod) + ")";
            if (cashPaid.HasValue && cashPaid.Value > fee.Total)
                status += "  ·  الباقي للعميل: " + Fmt.Money(cashPaid.Value - fee.Total);
            SetStatus(status, true);
            if (Session.Settings.AutoPrintExit)
                PrintSafely(ReceiptBuilder.ExitInvoice(closed, fee, Session.Settings, cashPaid), "فاتورة " + closed.Id);

            ClearPending();
            txtPlate.Clear();
            RefreshAll();
        }

        /// <summary>المبلغ المكتوب في خانة "المستلم" (يقرأ النص مباشرة حتى قبل خروج المؤشر من الخانة).</summary>
        private decimal PaidAmount()
        {
            decimal value;
            string text = numPaid.Text.Replace(",", "").Trim();
            if (decimal.TryParse(text, System.Globalization.NumberStyles.Number,
                                 System.Globalization.CultureInfo.CurrentCulture, out value) ||
                decimal.TryParse(text, System.Globalization.NumberStyles.Number,
                                 System.Globalization.CultureInfo.InvariantCulture, out value))
                return value < 0 ? 0 : value;
            return numPaid.Value;
        }

        /// <summary>يحسب الباقي للعميل ويعرضه بلون واضح.</summary>
        private void UpdateChange()
        {
            if (pendingFee == null || lblChange == null) return;
            decimal paid = PaidAmount();
            if (paid <= 0)
            {
                lblChange.Text = "اكتب المبلغ المستلم لحساب الباقي";
                lblChange.ForeColor = Theme.Muted;
                lblChange.BackColor = Theme.Field;
            }
            else if (paid < pendingFee.Total)
            {
                lblChange.Text = "ناقص: " + Fmt.Money(pendingFee.Total - paid);
                lblChange.ForeColor = Theme.Danger;
                lblChange.BackColor = Theme.DangerLight;
            }
            else
            {
                lblChange.Text = "الباقي للعميل: " + Fmt.Money(paid - pendingFee.Total);
                lblChange.ForeColor = Theme.BrandDark;
                lblChange.BackColor = Theme.BrandLight;
            }
        }

        private void ClearPending()
        {
            pendingTicket = null;
            pendingFee = null;
            SelectCountry(PlateCountries.Yemen);   // نرجع للافتراضي بعد كل خروج
            receiptContent.Visible = false;
            receiptPlaceholder.Visible = true;
            txtPlate.Focus();
        }

        private void CancelSelectedTicket()
        {
            if (gridInside.CurrentRow == null)
            {
                Ui.Warn(this, "اختر تذكرة من الجدول أولًا.");
                return;
            }
            int id = Convert.ToInt32(gridInside.CurrentRow.Cells["Id"].Value);
            string plate = Convert.ToString(gridInside.CurrentRow.Cells["Plate"].Value);
            if (!Ui.Confirm(this, "إلغاء التذكرة #" + id + " للمركبة " + plate + "؟\nتُستخدم فقط إذا سُجّل الدخول بالخطأ، ولا يُحتسب لها مبلغ."))
                return;

            if (Ui.Run(this, () => parking.CancelTicket(parking.FindVehicleInside("#" + id))))
            {
                SetStatus("تم إلغاء التذكرة #" + id, true);
                if (pendingTicket != null && pendingTicket.Id == id) ClearPending();
                RefreshAll();
            }
        }

        private void ReprintLast()
        {
            if (!ThermalPrinter.HasLastReceipt)
            {
                SetStatus("لا يوجد إيصال سابق لإعادة طباعته.", false);
                return;
            }
            Ui.Run(this, () => ThermalPrinter.ReprintLast(Session.Settings));
        }

        /// <summary>الطباعة لا يجب أن تُفشل العملية: إذا فشلت نسجل العملية ونخبر المستخدم فقط.</summary>
        private void PrintSafely(List<ReceiptLine> lines, string jobName)
        {
            try
            {
                ThermalPrinter.Print(lines, Session.Settings, jobName);
            }
            catch (Exception ex)
            {
                Ui.Warn(this, "تم حفظ العملية، لكن تعذرت الطباعة:\n" + ex.Message + "\n\nيمكنك إعادة الطباعة بـ F5 بعد إصلاح الطابعة.");
            }
        }

        private void OpenDialog(Form dialog)
        {
            using (dialog)
            {
                dialog.ShowDialog(this);
            }
            RefreshAll();
        }

        private void OpenSettings()
        {
            using (var form = new SettingsForm())
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    SetStatus("تم حفظ الإعدادات. بعض التغييرات (مثل الشعار والاسم) تظهر بعد تسجيل الدخول مرة أخرى.", true);
                }
            }
            RefreshAll();
        }

        private void CloseShift()
        {
            using (var form = new ShiftCloseForm())
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    // بعد إقفال الوردية يجب تسجيل الدخول من جديد لفتح وردية جديدة
                    LogoutRequested = true;
                    Close();
                }
            }
        }

        private void Logout()
        {
            if (!Ui.Confirm(this, "تسجيل الخروج؟ (الوردية تبقى مفتوحة حتى تقفلها)")) return;
            LogoutRequested = true;
            Close();
        }

        // =====================================================================
        // التحديث الدوري
        // =====================================================================

        private int secondsSinceRefresh;

        private void OnClockTick()
        {
            DateTime now = DateTime.Now;
            lblClock.Text = Fmt.Time(now);
            lblDate.Text = Fmt.Date(now);

            // تحديث الجدول وعدد المواقف كل 30 ثانية (مفيد عند وجود أكثر من بوابة)
            secondsSinceRefresh++;
            if (secondsSinceRefresh >= 30) RefreshAll();
        }

        private void RefreshAll()
        {
            secondsSinceRefresh = 0;
            DateTime now = DateTime.Now;
            lblClock.Text = Fmt.Time(now);
            lblDate.Text = Fmt.Date(now);
            lblUser.Text = Session.CurrentUser.FullName;

            try
            {
                lblAvailable.Text = parking.GetAvailableSpaces() + " / " + Session.Settings.Capacity;
                FillInsideGrid(parking.GetVehiclesInside(), now);
            }
            catch (Exception ex)
            {
                SetStatus("تعذر تحديث البيانات: " + ex.Message, false);
            }
        }

        private void FillInsideGrid(List<Ticket> tickets, DateTime now)
        {
            int? selectedId = null;
            if (gridInside.CurrentRow != null) selectedId = Convert.ToInt32(gridInside.CurrentRow.Cells["Id"].Value);

            PricingRules rules = Session.Settings.ToPricingRules();
            gridInside.Rows.Clear();
            foreach (Ticket t in tickets)
            {
                FeeResult estimate = PricingCalculator.Calculate(t.EntryTime, now, rules, false, false);
                int index = gridInside.Rows.Add(t.Id, t.PlateNumber,
                                                t.CountryLabel, t.VehicleType, Fmt.Time(t.EntryTime),
                                                estimate.DurationText, Fmt.Number(estimate.Total));
                if (selectedId.HasValue && selectedId.Value == t.Id)
                    gridInside.CurrentCell = gridInside.Rows[index].Cells[0];
            }
        }

        private void SetStatus(string message, bool success)
        {
            lblStatus.Text = DateTime.Now.ToString("HH:mm") + "  " + message;
            lblStatus.ForeColor = success ? Theme.Brand : Theme.Danger;
        }
    }
}
