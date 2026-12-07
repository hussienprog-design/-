using System;
using System.Drawing;
using System.Windows.Forms;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Data;
using ParkingSystem.Core.Services;

namespace ParkingSystem.App.Forms
{
    /// <summary>
    /// شاشة الاشتراك: تعرض رمز الجهاز وحالة الاشتراك، ويُلصق فيها مفتاح التجديد.
    /// تظهر تلقائيًا عند انتهاء الاشتراك أو الفترة التجريبية، ويمكن فتحها من الإعدادات.
    /// </summary>
    public class LicenseForm : BaseForm
    {
        private readonly TextBox txtKey;
        private readonly Label lblStatus;

        public LicenseForm()
        {
            Text = "اشتراك البرنامج";
            SetFixedSize(620, 560);
            StartPosition = FormStartPosition.CenterScreen;
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill };
            Controls.Add(card);
            var layout = Ui.Table(1, 9);
            card.Controls.Add(layout);

            lblStatus = Ui.Label("", 13, true);
            lblStatus.MaximumSize = new Size(540, 0);

            var txtMachine = Ui.TextBox(16);
            txtMachine.ReadOnly = true;
            txtMachine.Text = Session.MachineCode;
            txtMachine.RightToLeft = RightToLeft.No;
            txtMachine.TextAlign = HorizontalAlignment.Center;

            RoundButton btnCopy = Ui.Secondary("نسخ رمز الجهاز");
            btnCopy.Click += (s, e) =>
            {
                Clipboard.SetText(Session.MachineCode);
                Ui.Info(this, "تم نسخ رمز الجهاز. أرسله لـ " + Brand.CompanyName + " ليرسلوا لك مفتاح التجديد.");
            };

            // المفتاح طويل، فيُلصق لصقًا (Ctrl+V) ولا يُكتب يدويًا
            txtKey = Ui.TextBox(12);
            txtKey.Multiline = true;
            txtKey.Height = 96;
            txtKey.WordWrap = true;
            txtKey.RightToLeft = RightToLeft.No;
            txtKey.Text = Session.Settings.LicenseKey;

            var buttons = Ui.Row();
            RoundButton btnPaste = Ui.Secondary("لصق المفتاح");
            btnPaste.Click += (s, e) => { if (Clipboard.ContainsText()) txtKey.Text = Clipboard.GetText().Trim(); };
            RoundButton btnActivate = Ui.Primary("تفعيل");
            btnActivate.Click += (s, e) => ActivateLicense();
            RoundButton btnClose = Ui.Secondary(Session.License != null && Session.License.CanUse ? "متابعة" : "إغلاق");
            btnClose.Click += (s, e) => Close();
            buttons.Controls.Add(btnActivate);
            buttons.Controls.Add(btnPaste);
            buttons.Controls.Add(btnClose);

            layout.Controls.Add(Ui.Heading("اشتراك البرنامج"), 0, 0);
            layout.Controls.Add(lblStatus, 0, 1);
            layout.Controls.Add(Ui.Label("1) رمز هذا الجهاز - أرسله عند التجديد:", 12, false, Theme.Muted), 0, 2);
            layout.Controls.Add(txtMachine, 0, 3);
            layout.Controls.Add(btnCopy, 0, 4);
            layout.Controls.Add(Ui.Label("2) الصق مفتاح التجديد اللي وصلك:", 12, false, Theme.Muted), 0, 5);
            layout.Controls.Add(txtKey, 0, 6);
            layout.Controls.Add(buttons, 0, 7);
            if (!LicenseKey.HasEmbeddedPublicKey)
            {
                Label dev = Ui.Label("تنبيه للمطوّر: هذه النسخة لا تحتوي المفتاح العام للبائع، فلن يُقبل أي مفتاح.", 10, false, Theme.Danger);
                dev.MaximumSize = new Size(540, 0);
                layout.Controls.Add(dev, 0, 8);
            }
            for (int i = 0; i < 9; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            ShowStatus();
        }

        private void ShowStatus()
        {
            lblStatus.Text = "الحالة: " + Session.License.Description;
            lblStatus.ForeColor = Session.License.IsLicensed && !Session.License.ShowWarning ? Theme.Brand
                                : (Session.License.CanUse ? Theme.Amber : Theme.Danger);
        }

        private void ActivateLicense()
        {
            string key = txtKey.Text.Trim();
            DateTime expiry;
            if (!LicenseKey.Validate(key, Session.MachineCode, out expiry))
            {
                Ui.Warn(this, "مفتاح التجديد غير صحيح لهذا الجهاز.\nتأكد أنك نسخته كاملًا، وأنه صادر لرمز هذا الجهاز.");
                return;
            }
            DateTime today = LicenseStatus.EffectiveToday(DateTime.Today, Session.Settings.LastRunDate);
            if (expiry.Date < today)
            {
                Ui.Warn(this, "هذا المفتاح منتهي (كان صالحًا حتى " + Fmt.Date(expiry) + "). اطلب مفتاح تجديد جديد.");
                return;
            }

            if (Ui.Run(this, () => new SettingsRepository().SaveValue("LicenseKey", key)))
            {
                Session.Settings.LicenseKey = key;
                Program.RefreshLicense();
                ShowStatus();
                Ui.Info(this, "تم تجديد الاشتراك بنجاح.\n" + Session.License.Description);
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }
}
