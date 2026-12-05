using System;
using System.Drawing;
using System.Windows.Forms;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Data;
using ParkingSystem.Core.Services;

namespace ParkingSystem.App.Forms
{
    /// <summary>
    /// شاشة تفعيل الترخيص.
    /// تظهر تلقائيًا عند انتهاء الفترة التجريبية، ويمكن فتحها من الإعدادات.
    /// </summary>
    public class LicenseForm : BaseForm
    {
        private readonly TextBox txtKey;
        private readonly Label lblStatus;

        public LicenseForm()
        {
            Text = "تفعيل البرنامج";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(560, 470);
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill };
            Controls.Add(card);
            var layout = Ui.Table(1, 8);
            card.Controls.Add(layout);

            lblStatus = Ui.Label("", 12, true);

            var txtMachine = Ui.TextBox(15);
            txtMachine.ReadOnly = true;
            txtMachine.Text = Session.MachineCode;
            txtMachine.RightToLeft = RightToLeft.No;
            txtMachine.TextAlign = HorizontalAlignment.Center;

            RoundButton btnCopy = Ui.Secondary("نسخ رمز الجهاز");
            btnCopy.Click += (s, e) =>
            {
                Clipboard.SetText(Session.MachineCode);
                Ui.Info(this, "تم نسخ رمز الجهاز. أرسله للبائع ليرسل لك مفتاح التفعيل.");
            };

            txtKey = Ui.TextBox(15);
            txtKey.RightToLeft = RightToLeft.No;
            txtKey.TextAlign = HorizontalAlignment.Center;
            txtKey.Text = Session.Settings.LicenseKey;

            var buttons = Ui.Row();
            RoundButton btnActivate = Ui.Primary("تفعيل");
            btnActivate.Click += (s, e) => ActivateLicense();
            RoundButton btnClose = Ui.Secondary("إغلاق");
            btnClose.Click += (s, e) => Close();
            buttons.Controls.Add(btnActivate);
            buttons.Controls.Add(btnClose);
            AcceptButton = btnActivate;

            layout.Controls.Add(Ui.Heading("تفعيل البرنامج"), 0, 0);
            layout.Controls.Add(lblStatus, 0, 1);
            layout.Controls.Add(Ui.Label("رمز هذا الجهاز (أرسله للبائع):", 12, false, Theme.Muted), 0, 2);
            layout.Controls.Add(txtMachine, 0, 3);
            layout.Controls.Add(btnCopy, 0, 4);
            layout.Controls.Add(Ui.Label("مفتاح التفعيل:", 12, false, Theme.Muted), 0, 5);
            layout.Controls.Add(txtKey, 0, 6);
            layout.Controls.Add(buttons, 0, 7);
            for (int i = 0; i < 8; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            ShowStatus();
        }

        private void ShowStatus()
        {
            lblStatus.Text = "الحالة: " + Session.License.Description;
            lblStatus.ForeColor = Session.License.IsLicensed ? Theme.Brand : (Session.License.CanUse ? Theme.Amber : Theme.Danger);
        }

        private void ActivateLicense()
        {
            string key = txtKey.Text.Trim().ToUpperInvariant();
            DateTime? expiry;
            if (!LicenseKey.Validate(key, Session.MachineCode, out expiry))
            {
                Ui.Warn(this, "مفتاح التفعيل غير صحيح لهذا الجهاز.");
                return;
            }
            if (expiry.HasValue && expiry.Value.Date < DateTime.Today)
            {
                Ui.Warn(this, "مفتاح التفعيل منتهي الصلاحية.");
                return;
            }

            if (Ui.Run(this, () => new SettingsRepository().SaveValue("LicenseKey", key)))
            {
                Session.Settings.LicenseKey = key;
                Program.RefreshLicense();
                ShowStatus();
                Ui.Info(this, "تم تفعيل البرنامج بنجاح.\n" + Session.License.Description);
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }
}
