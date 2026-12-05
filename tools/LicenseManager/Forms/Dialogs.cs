using System;
using System.Drawing;
using System.Windows.Forms;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Services;

namespace LicenseManager.Forms
{
    /// <summary>إضافة عميل أو تعديل بياناته.</summary>
    public class CustomerForm : BaseForm
    {
        private readonly Customer customer;
        private readonly TextBox txtName, txtPhone, txtLocation, txtMachine, txtNotes;
        private readonly NumericUpDown numPrice;
        private readonly CheckBox chkActive;

        public CustomerForm(Customer existing)
        {
            customer = existing ?? new Customer { IsActive = true };
            Text = existing == null ? "عميل جديد" : "تعديل العميل";
            SetFixedSize(600, 520);
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill };
            Controls.Add(card);
            var stack = Ui.Table(1, 4);
            card.Controls.Add(stack);

            TableLayoutPanel f = Ui.FormGrid(190);
            txtName = Ui.TextBox();
            txtPhone = Ui.TextBox();
            txtLocation = Ui.TextBox();
            txtMachine = Ui.TextBox(15);
            txtMachine.RightToLeft = RightToLeft.No;
            txtMachine.TextAlign = HorizontalAlignment.Center;
            txtMachine.CharacterCasing = CharacterCasing.Upper;
            numPrice = Ui.Number(0, 1000000000m, 2);
            txtNotes = Ui.TextBox();
            chkActive = Ui.Check("العميل نشط");

            Ui.AddField(f, "اسم العميل / المنشأة", txtName);
            Ui.AddField(f, "الجوال", txtPhone);
            Ui.AddField(f, "المكان", txtLocation);
            Ui.AddField(f, "رمز الجهاز", txtMachine);
            Ui.AddField(f, "الاشتراك الشهري (" + Fmt.Currency + ")", numPrice);
            Ui.AddField(f, "ملاحظات", txtNotes);
            Ui.AddField(f, "", chkActive);

            Label hint = Ui.Label("رمز الجهاز يظهر عند العميل في: الإعدادات ← الاشتراك (أو شاشة الاشتراك عند انتهاء التجربة).", 10, false, Theme.Muted);
            hint.MaximumSize = new Size(520, 0);

            var buttons = Ui.Row();
            RoundButton btnSave = Ui.Primary("حفظ");
            btnSave.Click += (s, e) => Save();
            RoundButton btnCancel = Ui.Secondary("إلغاء");
            btnCancel.Click += (s, e) => Close();
            buttons.Controls.Add(btnSave);
            buttons.Controls.Add(btnCancel);
            AcceptButton = btnSave;

            stack.Controls.Add(Ui.Heading(Text), 0, 0);
            stack.Controls.Add(f, 0, 1);
            stack.Controls.Add(hint, 0, 2);
            stack.Controls.Add(buttons, 0, 3);
            for (int i = 0; i < 4; i++) stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            txtName.Text = customer.Name;
            txtPhone.Text = customer.Phone;
            txtLocation.Text = customer.Location;
            txtMachine.Text = customer.MachineCode;
            numPrice.Value = Math.Min(numPrice.Maximum, customer.MonthlyPrice);
            txtNotes.Text = customer.Notes;
            chkActive.Checked = customer.IsActive;
        }

        private void Save()
        {
            var c = new Customer
            {
                Id = customer.Id,
                Name = txtName.Text,
                Phone = txtPhone.Text,
                Location = txtLocation.Text,
                MachineCode = txtMachine.Text,
                MonthlyPrice = numPrice.Value,
                Notes = txtNotes.Text,
                IsActive = chkActive.Checked,
                ExpiryDate = customer.ExpiryDate
            };
            if (Ui.Run(this, () => ManagerData.SaveCustomer(c)))
            {
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }

    /// <summary>تجديد اشتراك عميل: عدد الأشهر والمبلغ، ثم توليد مفتاح التجديد.</summary>
    public class RenewForm : BaseForm
    {
        private readonly Customer customer;
        private readonly NumericUpDown numMonths, numAmount;
        private readonly Label lblPeriod;
        private readonly TextBox txtNotes;

        public Renewal Result { get; private set; }

        public RenewForm(Customer c)
        {
            customer = c;
            Text = "تجديد اشتراك - " + c.Name;
            SetFixedSize(600, 500);
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill, BorderColor = Theme.Brand };
            Controls.Add(card);
            var stack = Ui.Table(1, 4);
            card.Controls.Add(stack);

            TableLayoutPanel f = Ui.FormGrid(170);
            Label current = Ui.Label(c.ExpiryDate.HasValue ? Fmt.Date(c.ExpiryDate.Value) + "  (" + c.StatusText + ")" : "لم يُفعَّل بعد", 12, true);
            numMonths = Ui.Number(1, 24, 0);
            numMonths.Value = 1;
            lblPeriod = Ui.Label("", 12, true, Theme.Brand);
            numAmount = Ui.Number(0, 1000000000m, 2);
            txtNotes = Ui.TextBox();
            numMonths.ValueChanged += (s, e) => UpdatePeriod();

            Ui.AddField(f, "رمز الجهاز", Ui.Label(c.MachineCode, 12, true));
            Ui.AddField(f, "الاشتراك الحالي ينتهي", current);
            Ui.AddField(f, "عدد الأشهر", numMonths);
            Ui.AddField(f, "الاشتراك الجديد", lblPeriod);
            Ui.AddField(f, "المبلغ المستلم (" + Fmt.Currency + ")", numAmount);
            Ui.AddField(f, "ملاحظات (مثل: تحويل)", txtNotes);

            var buttons = Ui.Row();
            RoundButton btnRenew = Ui.Primary("تجديد وتوليد المفتاح");
            btnRenew.Click += (s, e) => Renew();
            RoundButton btnCancel = Ui.Secondary("إلغاء");
            btnCancel.Click += (s, e) => Close();
            buttons.Controls.Add(btnRenew);
            buttons.Controls.Add(btnCancel);

            stack.Controls.Add(Ui.Heading("تجديد اشتراك: " + c.Name), 0, 0);
            stack.Controls.Add(f, 0, 1);
            stack.Controls.Add(buttons, 0, 2);
            for (int i = 0; i < 3; i++) stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            UpdatePeriod();
        }

        private void UpdatePeriod()
        {
            DateTime from = ManagerData.NextStartDate(customer);
            DateTime to = from.AddMonths((int)numMonths.Value).AddDays(-1);
            lblPeriod.Text = "من " + Fmt.Date(from) + " إلى " + Fmt.Date(to);
            numAmount.Value = Math.Min(numAmount.Maximum, customer.MonthlyPrice * numMonths.Value);
        }

        private void Renew()
        {
            Renewal r = null;
            if (!Ui.Run(this, () => { r = ManagerData.Renew(customer, (int)numMonths.Value, numAmount.Value, txtNotes.Text); }))
                return;
            Result = r;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /// <summary>عرض مفتاح التجديد مع أزرار النسخ لإرساله للعميل.</summary>
    public class RenewResultForm : BaseForm
    {
        public RenewResultForm(Customer c, Renewal r)
        {
            Text = "مفتاح التجديد - " + c.Name;
            SetFixedSize(640, 460);
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill };
            Controls.Add(card);
            var stack = Ui.Table(1, 5);
            card.Controls.Add(stack);

            var txtKey = new TextBox
            {
                Multiline = true, ReadOnly = true, WordWrap = true, Height = 110, Dock = DockStyle.Fill,
                Font = new Font("Consolas", 12), RightToLeft = RightToLeft.No, BackColor = Theme.Field,
                Text = r.LicenseKey, Margin = new Padding(4, 8, 4, 8)
            };

            var buttons = Ui.Row();
            RoundButton btnWhatsApp = Ui.Primary("نسخ رسالة واتساب");
            btnWhatsApp.Click += (s, e) =>
            {
                Clipboard.SetText(ManagerData.WhatsAppMessage(c, r));
                Ui.Info(this, "تم نسخ الرسالة. الصقها في واتساب العميل.");
            };
            RoundButton btnCopy = Ui.Secondary("نسخ المفتاح فقط");
            btnCopy.Click += (s, e) =>
            {
                Clipboard.SetText(r.LicenseKey);
                Ui.Info(this, "تم نسخ المفتاح.");
            };
            RoundButton btnClose = Ui.Secondary("إغلاق");
            btnClose.Click += (s, e) => Close();
            buttons.Controls.Add(btnWhatsApp);
            buttons.Controls.Add(btnCopy);
            buttons.Controls.Add(btnClose);

            stack.Controls.Add(Ui.Heading("تم التجديد ✓"), 0, 0);
            stack.Controls.Add(Ui.Label(c.Name + "  ·  حتى " + Fmt.Date(r.ToDate) + "  ·  " + Fmt.Money(r.Amount), 13, true, Theme.Brand), 0, 1);
            stack.Controls.Add(txtKey, 0, 2);
            stack.Controls.Add(Ui.Label("العميل يلصق المفتاح في: الإعدادات ← الاشتراك ← تجديد الاشتراك.", 11, false, Theme.Muted), 0, 3);
            stack.Controls.Add(buttons, 0, 4);
            for (int i = 0; i < 5; i++) stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }
    }

    /// <summary>
    /// مفاتيح التوقيع: إنشاؤها أول مرة، نسخ احتياطي للمفتاح الخاص، وكتابة المفتاح العام في مشروع البرنامج.
    /// </summary>
    public class KeysForm : BaseForm
    {
        private readonly Label lblState;
        private readonly TextBox txtPublic;

        public KeysForm(bool firstRun)
        {
            Text = "مفاتيح التوقيع";
            SetFixedSize(760, 760);
            StartPosition = FormStartPosition.CenterScreen;
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill, AutoScroll = true };
            Controls.Add(card);
            var stack = Ui.Table(1, 7);
            stack.Dock = DockStyle.Top;
            stack.AutoSize = true;
            card.Controls.Add(stack);

            Label explain = Ui.Label(
                "المفتاح الخاص: يبقى في جهازك فقط، وبه تُولّد مفاتيح تجديد العملاء. احفظ منه نسخة احتياطية في مكان آمن،\n" +
                "لأنك إذا فقدته لن تستطيع تجديد اشتراكات العملاء الحاليين.\n\n" +
                "المفتاح العام: يوضع داخل برنامج المواقف ليتحقق من المفاتيح. اضغط \"حفظ في مشروع البرنامج\" ثم أعد بناء البرنامج.",
                11, false, Theme.Ink);
            explain.MaximumSize = new Size(680, 0);

            lblState = Ui.Label("", 12, true);
            txtPublic = new TextBox
            {
                Multiline = true, ReadOnly = true, WordWrap = true, Height = 90, Dock = DockStyle.Fill,
                Font = new Font("Consolas", 10), RightToLeft = RightToLeft.No, BackColor = Theme.Field, Margin = new Padding(4, 6, 4, 6)
            };

            var row1 = Ui.Row();
            RoundButton btnCreate = Ui.Primary("إنشاء المفاتيح");
            btnCreate.Click += (s, e) =>
            {
                if (Ui.Run(this, () => SigningKeys.Create())) { Refresh2(); Ui.Info(this, "تم إنشاء المفاتيح. خذ نسخة احتياطية من المفتاح الخاص الآن."); }
            };
            RoundButton btnImport = Ui.Secondary("استيراد مفتاح خاص");
            btnImport.Click += (s, e) => ImportKey();
            row1.Controls.Add(btnCreate);
            row1.Controls.Add(btnImport);

            var row2 = Ui.Row();
            RoundButton btnProject = Ui.Primary("حفظ في مشروع البرنامج");
            btnProject.Click += (s, e) => SaveToProject();
            RoundButton btnBackup = Ui.Secondary("نسخة احتياطية للمفتاح الخاص");
            btnBackup.Click += (s, e) => BackupPrivateKey();
            RoundButton btnClose = Ui.Secondary(firstRun ? "متابعة" : "إغلاق");
            btnClose.Click += (s, e) => Close();
            row2.Controls.Add(btnProject);
            row2.Controls.Add(btnBackup);
            row2.Controls.Add(btnClose);

            stack.Controls.Add(Ui.Heading("مفاتيح التوقيع"), 0, 0);
            stack.Controls.Add(explain, 0, 1);
            stack.Controls.Add(lblState, 0, 2);
            stack.Controls.Add(row1, 0, 3);
            stack.Controls.Add(Ui.Label("المفتاح العام:", 11, false, Theme.Muted), 0, 4);
            stack.Controls.Add(txtPublic, 0, 5);
            stack.Controls.Add(row2, 0, 6);
            for (int i = 0; i < 7; i++) stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Refresh2();
        }

        private void Refresh2()
        {
            bool exists = SigningKeys.Exists;
            lblState.Text = exists ? "المفاتيح جاهزة ✓" : "لا توجد مفاتيح بعد. اضغط \"إنشاء المفاتيح\" (مرة واحدة فقط).";
            lblState.ForeColor = exists ? Theme.Brand : Theme.Danger;
            txtPublic.Text = exists ? SigningKeys.PublicKey : "";
        }

        private void ImportKey()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = "مفتاح خاص|*.key";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (SigningKeys.Exists && !Ui.Confirm(this, "سيتم استبدال المفتاح الخاص الحالي. متأكد؟")) return;
                if (Ui.Run(this, () => SigningKeys.Import(dialog.FileName))) { Refresh2(); Ui.Info(this, "تم الاستيراد."); }
            }
        }

        private void BackupPrivateKey()
        {
            if (!SigningKeys.Exists) return;
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = "مفتاح خاص|*.key";
                dialog.FileName = "naqra-private-" + DateTime.Today.ToString("yyyyMMdd") + ".key";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                if (Ui.Run(this, () => System.IO.File.Copy(SigningKeys.PrivateKeyPath, dialog.FileName, true)))
                    Ui.Info(this, "تم حفظ النسخة. احفظها على فلاشة أو مكان آمن، ولا ترسلها لأحد.");
            }
        }

        private void SaveToProject()
        {
            if (!SigningKeys.Exists) return;
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = "اختر مجلد المشروع (الذي فيه ParkingSystem.sln)";
                dialog.SelectedPath = @"C:\Projects\ParkingSystem";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = null;
                if (Ui.Run(this, () => { path = SigningKeys.WritePublicKeyToProject(dialog.SelectedPath); }))
                    Ui.Info(this, "تم حفظ المفتاح العام في:\n" + path + "\n\nالآن أعد بناء برنامج المواقف (Rebuild) ليُضمَّن فيه، ثم ارفع التعديل على GitHub.");
            }
        }
    }
}
