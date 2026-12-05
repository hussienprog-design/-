using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Windows.Forms;
using ParkingSystem.App.Printing;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Data;
using ParkingSystem.Core.Models;
using ParkingSystem.Core.Services;

namespace ParkingSystem.App.Forms
{
    /// <summary>
    /// شاشة الإعدادات (للمدير فقط). كل ما يحتاجه العميل لتخصيص النظام بدون تعديل الكود.
    /// الأقسام في القائمة اليمنى، ومحتوى القسم المختار في اليسار.
    /// </summary>
    public class SettingsForm : BaseForm
    {
        private readonly Panel content;
        private readonly Dictionary<string, Control> sections = new Dictionary<string, Control>();
        private readonly List<RoundButton> sectionButtons = new List<RoundButton>();

        // المنشأة
        private TextBox txtBusinessName, txtGateName, txtAddress, txtPhone, txtVatNumber;
        private PictureBox picLogo;
        private string logoPath;

        // الأسعار
        private NumericUpDown numCapacity, numFirstHour, numExtraHour, numDailyMax, numGrace, numLostFee, numMonthly, numRental;

        // الضريبة
        private CheckBox chkVatEnabled, chkIncludeVat;
        private NumericUpDown numVatRate;

        // الطابعة
        private ComboBox cmbPrinter, cmbPaper;
        private CheckBox chkAutoEntry, chkAutoExit, chkPrintLogo, chkPrintQr, chkPreview;
        private TextBox txtFooter;

        // النسخ الاحتياطي
        private TextBox txtBackupFolder;
        private Label lblLicense;

        public SettingsForm()
        {
            Text = "إعدادات النظام";
            SetFixedSize(1120, 720);
            Padding = new Padding(20);

            var root = Ui.Table(2, 2);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 240));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
            Controls.Add(root);

            // القائمة الجانبية
            var navCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(10) };
            var nav = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                RightToLeft = RightToLeft.Yes
            };
            navCard.Controls.Add(nav);
            root.Controls.Add(navCard, 0, 0);

            content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4) };
            root.Controls.Add(content, 1, 0);

            AddSection(nav, "المنشأة", BuildBusinessSection());
            AddSection(nav, "الموقف والأسعار", BuildPricingSection());
            AddSection(nav, "الضريبة", BuildVatSection());
            AddSection(nav, "الطابعة والإيصال", BuildPrinterSection());
            AddSection(nav, "الاشتراك", BuildLicenseSection());
            AddSection(nav, "النسخ الاحتياطي", BuildBackupSection());

            // أزرار الحفظ
            var buttons = Ui.Row();
            RoundButton btnSave = Ui.Primary("حفظ الإعدادات");
            btnSave.Click += (s, e) => Save();
            RoundButton btnCancel = Ui.Secondary("إلغاء");
            btnCancel.Click += (s, e) => Close();
            buttons.Controls.Add(btnSave);
            buttons.Controls.Add(btnCancel);
            root.Controls.Add(buttons, 1, 1);

            LoadValues(Session.Settings);
            ShowSection("المنشأة");
        }

        // =====================================================================
        // الأقسام
        // =====================================================================

        private void AddSection(FlowLayoutPanel nav, string title, Control section)
        {
            sections[title] = section;
            RoundButton b = Ui.Button(title, Color.White, Theme.Ink, 12);
            b.Width = 200;
            b.Height = 48;
            b.Click += (s, e) => ShowSection(title);
            sectionButtons.Add(b);
            nav.Controls.Add(b);
        }

        private void ShowSection(string title)
        {
            content.Controls.Clear();
            content.Controls.Add(sections[title]);
            foreach (RoundButton b in sectionButtons)
            {
                bool active = b.Text == title;
                b.BackColor = active ? Theme.BrandLight : Color.White;
                b.ForeColor = active ? Theme.BrandDark : Theme.Ink;
                b.Invalidate();
            }
        }

        /// <summary>بطاقة قسم: عنوان + نموذج حقول.</summary>
        private static CardPanel SectionCard(string title, string hint, out TableLayoutPanel form)
        {
            var card = new CardPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(24, 20, 24, 20) };
            var stack = Ui.Table(1, 3);
            stack.Dock = DockStyle.Top;
            stack.AutoSize = true;
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.Controls.Add(Ui.Heading(title), 0, 0);
            if (!string.IsNullOrEmpty(hint))
            {
                Label h = Ui.Label(hint, 11, false, Theme.Muted);
                h.MaximumSize = new Size(680, 0);
                stack.Controls.Add(h, 0, 1);
            }
            form = Ui.FormGrid(230);
            stack.Controls.Add(form, 0, 2);
            card.Controls.Add(stack);
            return card;
        }

        private Control BuildBusinessSection()
        {
            TableLayoutPanel f;
            CardPanel card = SectionCard("بيانات المنشأة", "تظهر في أعلى الشاشة وفي رأس كل إيصال.", out f);

            txtBusinessName = Ui.TextBox();
            txtGateName = Ui.TextBox();
            txtAddress = Ui.TextBox();
            txtPhone = Ui.TextBox();
            txtVatNumber = Ui.TextBox();
            txtPhone.RightToLeft = RightToLeft.No;
            txtVatNumber.RightToLeft = RightToLeft.No;
            txtVatNumber.MaxLength = 30;

            Ui.AddField(f, "اسم المنشأة", txtBusinessName);
            Ui.AddField(f, "اسم البوابة / الجهاز", txtGateName);
            Ui.AddField(f, "العنوان", txtAddress);
            Ui.AddField(f, "رقم الجوال", txtPhone);
            Ui.AddField(f, "الرقم الضريبي", txtVatNumber);

            picLogo = new PictureBox
            {
                Size = new Size(110, 110), SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Theme.Field, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(4)
            };
            RoundButton btnPick = Ui.Secondary("اختيار شعار");
            btnPick.Click += (s, e) => PickLogo();
            RoundButton btnClear = Ui.Secondary("الشعار الافتراضي");
            btnClear.Click += (s, e) => { logoPath = ""; SetLogoPreview(null); };
            var logoRow = Ui.Row();
            logoRow.Controls.Add(picLogo);
            logoRow.Controls.Add(btnPick);
            logoRow.Controls.Add(btnClear);
            Ui.AddField(f, "الشعار", logoRow);
            return card;
        }

        private Control BuildPricingSection()
        {
            TableLayoutPanel f;
            CardPanel card = SectionCard("الموقف والأسعار",
                "طريقة الحساب: سعر أول ساعة + سعر كل ساعة إضافية (الساعة الناقصة تُحسب ساعة كاملة)، " +
                "ولا يتجاوز سعر اليوم الواحد الحد الأقصى اليومي. فترة السماح = دقائق مجانية في البداية.", out f);

            numCapacity = Ui.Number(1, 100000, 0);
            numFirstHour = Ui.Number(0, 100000, 2);
            numExtraHour = Ui.Number(0, 100000, 2);
            numDailyMax = Ui.Number(0, 100000, 2);
            numGrace = Ui.Number(0, 1440, 0);
            numLostFee = Ui.Number(0, 100000, 2);
            numMonthly = Ui.Number(0, 1000000000m, 2);
            numRental = Ui.Number(0, 1000000000m, 2);

            Ui.AddField(f, "السعة الكلية (عدد المواقف)", numCapacity);
            Ui.AddField(f, "سعر أول ساعة (ر.ي)", numFirstHour);
            Ui.AddField(f, "سعر كل ساعة إضافية (ر.ي)", numExtraHour);
            Ui.AddField(f, "الحد الأقصى اليومي (0 = بدون)", numDailyMax);
            Ui.AddField(f, "فترة السماح (دقيقة)", numGrace);
            Ui.AddField(f, "غرامة فقدان التذكرة (ر.ي)", numLostFee);
            Ui.AddField(f, "سعر الاشتراك الشهري (ر.ي)", numMonthly);
            Ui.AddField(f, "إيجار الموقف الثابت شهريًا (ر.ي)", numRental);
            return card;
        }

        private Control BuildVatSection()
        {
            TableLayoutPanel f;
            CardPanel card = SectionCard("ضريبة القيمة المضافة",
                "إذا كانت المنشأة مسجلة في الضريبة، يُطبع الإيصال كفاتورة ضريبية مبسطة مع رمز QR " +
                "(متطلبات المرحلة الأولى من الفوترة الإلكترونية).", out f);

            chkVatEnabled = Ui.Check("المنشأة مسجلة في ضريبة القيمة المضافة");
            numVatRate = Ui.Number(0, 100, 2);
            chkIncludeVat = Ui.Check("الأسعار المكتوبة شاملة الضريبة");

            Ui.AddField(f, "التسجيل الضريبي", chkVatEnabled);
            Ui.AddField(f, "نسبة الضريبة %", numVatRate);
            Ui.AddField(f, "طريقة التسعير", chkIncludeVat);
            return card;
        }

        private Control BuildPrinterSection()
        {
            TableLayoutPanel f;
            CardPanel card = SectionCard("الطابعة الحرارية والإيصال",
                "ثبّت تعريف الطابعة الحرارية في ويندوز أولًا، ثم اخترها هنا. " +
                "خيار المعاينة يعرض الإيصال على الشاشة بدل طباعته (مفيد للتجربة بدون طابعة).", out f);

            cmbPrinter = Ui.Combo("(الطابعة الافتراضية في ويندوز)");
            try
            {
                foreach (string name in PrinterSettings.InstalledPrinters) cmbPrinter.Items.Add(name);
            }
            catch
            {
                // لا توجد خدمة طباعة على الجهاز
            }

            cmbPaper = Ui.Combo("80 مم", "58 مم");
            chkAutoEntry = Ui.Check("طباعة تذكرة تلقائيًا عند الدخول");
            chkAutoExit = Ui.Check("طباعة فاتورة تلقائيًا عند الخروج");
            chkPrintLogo = Ui.Check("إظهار الشعار في الإيصال");
            chkPrintQr = Ui.Check("طباعة رمز QR الضريبي");
            chkPreview = Ui.Check("معاينة على الشاشة بدل الطباعة");
            txtFooter = Ui.TextBox();

            RoundButton btnTest = Ui.Secondary("طباعة إيصال تجريبي");
            btnTest.Click += (s, e) => TestPrint();

            Ui.AddField(f, "الطابعة", cmbPrinter);
            Ui.AddField(f, "عرض الورق", cmbPaper);
            Ui.AddField(f, "", chkAutoEntry);
            Ui.AddField(f, "", chkAutoExit);
            Ui.AddField(f, "", chkPrintLogo);
            Ui.AddField(f, "", chkPrintQr);
            Ui.AddField(f, "", chkPreview);
            Ui.AddField(f, "نص أسفل الإيصال", txtFooter);
            Ui.AddField(f, "", btnTest);
            return card;
        }

        private Control BuildLicenseSection()
        {
            TableLayoutPanel f;
            CardPanel card = SectionCard("اشتراك البرنامج", "الاشتراك شهري. عند التجديد أرسل رمز الجهاز لشركة نقرة، وسيصلك مفتاح تجديد تلصقه هنا.", out f);

            lblLicense = Ui.Label("", 12, true);
            var txtMachine = Ui.TextBox();
            txtMachine.ReadOnly = true;
            txtMachine.RightToLeft = RightToLeft.No;
            txtMachine.Text = Session.MachineCode;

            RoundButton btnActivate = Ui.Primary("تجديد الاشتراك");
            btnActivate.Click += (s, e) =>
            {
                using (var form = new LicenseForm()) form.ShowDialog(this);
                UpdateLicenseLabel();
            };

            RoundButton btnCopy = Ui.Secondary("نسخ رمز الجهاز");
            btnCopy.Click += (s, e) =>
            {
                Clipboard.SetText(Session.MachineCode);
                Ui.Info(this, "تم نسخ رمز الجهاز:\n" + Session.MachineCode + "\n\nأرسله لشركة نقرة عند التجديد.");
            };

            Ui.AddField(f, "الحالة", lblLicense);
            Ui.AddField(f, "رمز الجهاز", txtMachine);
            Ui.AddField(f, "", btnCopy);
            Ui.AddField(f, "", btnActivate);
            UpdateLicenseLabel();
            return card;
        }

        private void UpdateLicenseLabel()
        {
            lblLicense.Text = Session.License.Description;
            lblLicense.ForeColor = !Session.License.IsLicensed ? Theme.Danger : (Session.License.ShowWarning ? Theme.Amber : Theme.Brand);
        }

        private Control BuildBackupSection()
        {
            TableLayoutPanel f;
            CardPanel card = SectionCard("النسخ الاحتياطي",
                "احفظ نسخة من قاعدة البيانات بشكل دوري (يفضّل على فلاشة أو قرص آخر). " +
                "الاستعادة تستبدل كل البيانات الحالية بالنسخة المختارة.", out f);

            txtBackupFolder = Ui.TextBox();
            RoundButton btnBrowse = Ui.Secondary("اختيار مجلد");
            btnBrowse.Click += (s, e) =>
            {
                using (var dialog = new FolderBrowserDialog())
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK) txtBackupFolder.Text = dialog.SelectedPath;
                }
            };

            RoundButton btnBackup = Ui.Primary("إنشاء نسخة احتياطية الآن");
            btnBackup.Click += (s, e) => BackupNow();
            RoundButton btnRestore = Ui.Button("استعادة من نسخة", Theme.DangerLight, Theme.Danger, 12);
            btnRestore.Click += (s, e) => RestoreBackup();

            var actions = Ui.Row();
            actions.Controls.Add(btnBackup);
            actions.Controls.Add(btnRestore);

            Ui.AddField(f, "مجلد النسخ", txtBackupFolder);
            Label backupHint = Ui.Label("اتركه فارغًا لاستخدام المجلد الافتراضي لـ SQL Server.", 10, false, Theme.Muted);
            Ui.AddField(f, "", backupHint);
            Ui.AddField(f, "", btnBrowse);
            Ui.AddField(f, "", actions);
            return card;
        }

        // =====================================================================
        // تحميل وحفظ القيم
        // =====================================================================

        private void LoadValues(AppSettings s)
        {
            txtBusinessName.Text = s.BusinessName;
            txtGateName.Text = s.GateName;
            txtAddress.Text = s.BusinessAddress;
            txtPhone.Text = s.BusinessPhone;
            txtVatNumber.Text = s.VatNumber;
            logoPath = s.LogoPath;
            SetLogoPreview(ThermalPrinter.LoadImage(logoPath));

            numCapacity.Value = Clamp(numCapacity, s.Capacity);
            numFirstHour.Value = Clamp(numFirstHour, s.FirstHourPrice);
            numExtraHour.Value = Clamp(numExtraHour, s.ExtraHourPrice);
            numDailyMax.Value = Clamp(numDailyMax, s.DailyMax);
            numGrace.Value = Clamp(numGrace, s.GraceMinutes);
            numLostFee.Value = Clamp(numLostFee, s.LostTicketFee);
            numMonthly.Value = Clamp(numMonthly, s.SubscriptionMonthlyPrice);
            numRental.Value = Clamp(numRental, s.RentalMonthlyPrice);

            chkVatEnabled.Checked = s.VatEnabled;
            numVatRate.Value = Clamp(numVatRate, s.VatRate);
            chkIncludeVat.Checked = s.PricesIncludeVat;

            int printerIndex = string.IsNullOrWhiteSpace(s.PrinterName) ? 0 : cmbPrinter.Items.IndexOf(s.PrinterName);
            if (printerIndex < 0)
            {
                // الطابعة المحفوظة غير مثبتة حاليًا: نعرضها حتى لا تضيع
                cmbPrinter.Items.Add(s.PrinterName);
                printerIndex = cmbPrinter.Items.Count - 1;
            }
            cmbPrinter.SelectedIndex = printerIndex;
            cmbPaper.SelectedIndex = s.PaperWidthMm == 58 ? 1 : 0;
            chkAutoEntry.Checked = s.AutoPrintEntry;
            chkAutoExit.Checked = s.AutoPrintExit;
            chkPrintLogo.Checked = s.PrintLogo;
            chkPrintQr.Checked = s.PrintZatcaQr;
            chkPreview.Checked = s.PrintPreview;
            txtFooter.Text = s.ReceiptFooter;

            // فارغ = مجلد النسخ الافتراضي لـ SQL Server (الأضمن من ناحية الصلاحيات)
            txtBackupFolder.Text = s.BackupFolder ?? "";
        }

        private static decimal Clamp(NumericUpDown num, decimal value)
        {
            if (value < num.Minimum) return num.Minimum;
            if (value > num.Maximum) return num.Maximum;
            return value;
        }

        /// <summary>يقرأ القيم من الشاشة إلى كائن إعدادات جديد (بدون حفظ).</summary>
        private AppSettings ReadValues()
        {
            AppSettings old = Session.Settings;
            return new AppSettings
            {
                BusinessName = txtBusinessName.Text.Trim(),
                GateName = txtGateName.Text.Trim(),
                BusinessAddress = txtAddress.Text.Trim(),
                BusinessPhone = txtPhone.Text.Trim(),
                VatNumber = txtVatNumber.Text.Trim(),
                LogoPath = logoPath ?? "",

                Capacity = (int)numCapacity.Value,
                FirstHourPrice = numFirstHour.Value,
                ExtraHourPrice = numExtraHour.Value,
                DailyMax = numDailyMax.Value,
                GraceMinutes = (int)numGrace.Value,
                LostTicketFee = numLostFee.Value,
                SubscriptionMonthlyPrice = numMonthly.Value,
                RentalMonthlyPrice = numRental.Value,

                VatEnabled = chkVatEnabled.Checked,
                VatRate = numVatRate.Value,
                PricesIncludeVat = chkIncludeVat.Checked,

                PrinterName = cmbPrinter.SelectedIndex <= 0 ? "" : Convert.ToString(cmbPrinter.SelectedItem),
                PaperWidthMm = cmbPaper.SelectedIndex == 1 ? 58 : 80,
                AutoPrintEntry = chkAutoEntry.Checked,
                AutoPrintExit = chkAutoExit.Checked,
                PrintLogo = chkPrintLogo.Checked,
                PrintZatcaQr = chkPrintQr.Checked,
                PrintPreview = chkPreview.Checked,
                ReceiptFooter = txtFooter.Text.Trim(),

                // هذه لا تُعدّل من هنا
                LicenseKey = old.LicenseKey,
                LicenseCustomer = old.LicenseCustomer,
                InstallDate = old.InstallDate,
                LastRunDate = old.LastRunDate,
                BackupFolder = txtBackupFolder.Text.Trim()
            };
        }

        private void Save()
        {
            AppSettings s = ReadValues();

            if (s.BusinessName.Length == 0) { Ui.Warn(this, "اكتب اسم المنشأة."); ShowSection("المنشأة"); return; }
            if (s.VatEnabled && s.VatRate <= 0) { Ui.Warn(this, "اكتب نسبة الضريبة."); ShowSection("الضريبة"); return; }

            if (Ui.Run(this, () => new SettingsRepository().Save(s)))
            {
                Session.Settings = s;
                DialogResult = DialogResult.OK;
                Close();
            }
        }

        // =====================================================================
        // الأزرار
        // =====================================================================

        private void PickLogo()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = "صور|*.png;*.jpg;*.jpeg;*.bmp";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                Ui.Run(this, () =>
                {
                    // ننسخ الشعار لمجلد البرنامج حتى لا يضيع إذا حُذف الملف الأصلي
                    string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ParkingSystem");
                    Directory.CreateDirectory(folder);
                    string target = Path.Combine(folder, "logo" + DateTime.Now.ToString("yyyyMMddHHmmss") + Path.GetExtension(dialog.FileName));
                    File.Copy(dialog.FileName, target, true);
                    logoPath = target;
                    SetLogoPreview(ThermalPrinter.LoadImage(target));
                });
            }
        }

        private void SetLogoPreview(Image image)
        {
            Image old = picLogo.Image;
            picLogo.Image = image ?? Brand.CreateLogo(); // بدون شعار خاص = شعار النظام
            if (old != null) old.Dispose();
        }

        private void TestPrint()
        {
            AppSettings s = ReadValues();
            DateTime now = DateTime.Now;
            var ticket = new Ticket
            {
                Id = 1, PlateNumber = "1234 أ ب ج", VehicleType = VehicleTypes.All[0],
                EntryTime = now.AddMinutes(-152), ExitTime = now, PaymentMethod = PaymentMethods.Cash,
                EntryUserName = Session.CurrentUser.FullName, ExitUserName = Session.CurrentUser.FullName
            };
            FeeResult fee = PricingCalculator.Calculate(ticket.EntryTime, now, s.ToPricingRules(), false, false);
            Ui.Run(this, () => ThermalPrinter.Print(ReceiptBuilder.ExitInvoice(ticket, fee, s), s, "إيصال تجريبي"));
        }

        private void BackupNow()
        {
            string path = null;
            if (Ui.Run(this, () => { path = new BackupRepository().Backup(txtBackupFolder.Text.Trim()); }))
            {
                Ui.Run(this, () => new SettingsRepository().SaveValue("BackupFolder", txtBackupFolder.Text.Trim()));
                Session.Settings.BackupFolder = txtBackupFolder.Text.Trim();
                Ui.Info(this, "تم إنشاء النسخة الاحتياطية:\n" + path);
            }
        }

        private void RestoreBackup()
        {
            string file;
            using (var picker = new RestorePickerForm())
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                file = picker.SelectedFile;
            }

            if (!Ui.Confirm(this, "سيتم استبدال كل البيانات الحالية بالنسخة:\n" + file + "\n\nهل أنت متأكد؟")) return;

            if (Ui.Run(this, () => new BackupRepository().Restore(file)))
            {
                Ui.Info(this, "تمت الاستعادة بنجاح. سيُعاد تشغيل البرنامج الآن.");
                Application.Restart();
                Environment.Exit(0);
            }
        }
    }

    /// <summary>
    /// اختيار نسخة للاستعادة: قائمة بآخر النسخ المسجلة في SQL Server (لا تحتاج صلاحية على المجلد)،
    /// أو اختيار ملف .bak من مكان آخر.
    /// </summary>
    public class RestorePickerForm : BaseForm
    {
        private readonly ListBox list;
        private readonly List<string> files = new List<string>();

        public string SelectedFile { get; private set; }

        public RestorePickerForm()
        {
            Text = "استعادة نسخة احتياطية";
            SetFixedSize(720, 460);
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill };
            Controls.Add(card);
            var t = Ui.Table(1, 3);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.Controls.Add(t);

            t.Controls.Add(Ui.Heading("اختر النسخة التي تريد الاستعادة منها"), 0, 0);

            list = new ListBox
            {
                Dock = DockStyle.Fill, Font = Theme.Font(12), BackColor = Theme.Field,
                BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, RightToLeft = RightToLeft.Yes
            };
            list.DoubleClick += (s, e) => Choose();
            t.Controls.Add(list, 0, 1);

            var buttons = Ui.Row();
            RoundButton btnRestore = Ui.Button("استعادة المحددة", Theme.DangerLight, Theme.Danger, 12);
            btnRestore.Click += (s, e) => Choose();
            RoundButton btnOther = Ui.Secondary("اختيار ملف آخر...");
            btnOther.Click += (s, e) => ChooseFile();
            RoundButton btnCancel = Ui.Secondary("إلغاء");
            btnCancel.Click += (s, e) => Close();
            buttons.Controls.Add(btnRestore);
            buttons.Controls.Add(btnOther);
            buttons.Controls.Add(btnCancel);
            t.Controls.Add(buttons, 0, 2);

            Load += (s, e) => LoadBackups();
        }

        private void LoadBackups()
        {
            Ui.Run(this, () =>
            {
                foreach (KeyValuePair<DateTime, string> b in new BackupRepository().GetRecentBackups())
                {
                    files.Add(b.Value);
                    list.Items.Add(Fmt.DateTimeText(b.Key) + "    " + System.IO.Path.GetFileName(b.Value));
                }
                if (list.Items.Count > 0) list.SelectedIndex = 0;
                else list.Items.Add("لا توجد نسخ مسجلة. استخدم \"اختيار ملف آخر...\"");
            });
        }

        private void Choose()
        {
            if (list.SelectedIndex < 0 || list.SelectedIndex >= files.Count) return;
            SelectedFile = files[list.SelectedIndex];
            DialogResult = DialogResult.OK;
            Close();
        }

        private void ChooseFile()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = "نسخ احتياطية|*.bak";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                SelectedFile = dialog.FileName;
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }
}
