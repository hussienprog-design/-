using System;
using System.Drawing;
using System.Windows.Forms;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Services;

namespace ParkingSystem.App.Forms
{
    /// <summary>شاشة تسجيل الدخول.</summary>
    public class LoginForm : BaseForm
    {
        private readonly TextBox txtUsername;
        private readonly TextBox txtPassword;

        public LoginForm()
        {
            Text = "تسجيل الدخول - " + Session.Settings.BusinessName;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            ClientSize = new Size(460, 540);
            Padding = new Padding(24);

            var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(32, 28, 32, 28) };
            Controls.Add(card);

            var layout = Ui.Table(1, 9);
            layout.AutoScroll = true;
            card.Controls.Add(layout);

            var logo = new Label
            {
                Text = "P",
                Size = new Size(72, 72),
                BackColor = Theme.Brand,
                ForeColor = Color.White,
                Font = Theme.Font(30, true),
                TextAlign = ContentAlignment.MiddleCenter,
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, 0, 12)
            };

            Label title = Ui.Label(Session.Settings.BusinessName, 18, true);
            title.Anchor = AnchorStyles.None;
            Label subtitle = Ui.Label("سجّل الدخول للمتابعة", 12, false, Theme.Muted);
            subtitle.Anchor = AnchorStyles.None;

            txtUsername = Ui.TextBox(15);
            txtPassword = Ui.TextBox(15);
            txtPassword.UseSystemPasswordChar = true;

            RoundButton btnLogin = Ui.Primary("دخول", 15);
            btnLogin.Dock = DockStyle.Fill;
            btnLogin.Height = 54;
            btnLogin.Click += (s, e) => DoLogin();
            AcceptButton = btnLogin;

            Label license = Ui.Label(Session.License == null ? "" : Session.License.Description, 10, false, Theme.Muted);
            license.Anchor = AnchorStyles.None;

            layout.Controls.Add(logo, 0, 0);
            layout.Controls.Add(title, 0, 1);
            layout.Controls.Add(subtitle, 0, 2);
            layout.Controls.Add(Ui.Label("اسم المستخدم", 12, false, Theme.Muted), 0, 3);
            layout.Controls.Add(txtUsername, 0, 4);
            layout.Controls.Add(Ui.Label("كلمة المرور", 12, false, Theme.Muted), 0, 5);
            layout.Controls.Add(txtPassword, 0, 6);
            layout.Controls.Add(btnLogin, 0, 7);
            layout.Controls.Add(license, 0, 8);
            for (int i = 0; i < 9; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Shown += (s, e) => txtUsername.Focus();
        }

        private void DoLogin()
        {
            bool ok = Ui.Run(this, () => new AuthService().Login(txtUsername.Text, txtPassword.Text));
            if (ok)
            {
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                txtPassword.SelectAll();
                txtPassword.Focus();
            }
        }
    }

    /// <summary>تغيير كلمة المرور (إجباري عند أول دخول للمدير الافتراضي).</summary>
    public class ChangePasswordForm : BaseForm
    {
        private readonly TextBox txtNew;
        private readonly TextBox txtConfirm;

        public ChangePasswordForm(bool required)
        {
            Text = "تغيير كلمة المرور";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(440, 380);
            Padding = new Padding(20);

            var card = new CardPanel { Dock = DockStyle.Fill };
            Controls.Add(card);
            var layout = Ui.Table(1, 7);
            card.Controls.Add(layout);

            txtNew = Ui.TextBox(14);
            txtNew.UseSystemPasswordChar = true;
            txtConfirm = Ui.TextBox(14);
            txtConfirm.UseSystemPasswordChar = true;

            RoundButton btnSave = Ui.Primary("حفظ");
            btnSave.Dock = DockStyle.Fill;
            btnSave.Click += (s, e) => Save();
            AcceptButton = btnSave;

            layout.Controls.Add(Ui.Heading("تغيير كلمة المرور"), 0, 0);
            layout.Controls.Add(Ui.Label(required ? "لأمان النظام، اختر كلمة مرور جديدة قبل المتابعة." : "اكتب كلمة المرور الجديدة.",
                                         11, false, Theme.Muted), 0, 1);
            layout.Controls.Add(Ui.Label("كلمة المرور الجديدة (6 أحرف على الأقل)", 12, false, Theme.Muted), 0, 2);
            layout.Controls.Add(txtNew, 0, 3);
            layout.Controls.Add(Ui.Label("تأكيد كلمة المرور", 12, false, Theme.Muted), 0, 4);
            layout.Controls.Add(txtConfirm, 0, 5);
            layout.Controls.Add(btnSave, 0, 6);
            for (int i = 0; i < 7; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        private void Save()
        {
            if (txtNew.Text != txtConfirm.Text)
            {
                Ui.Warn(this, "كلمتا المرور غير متطابقتين.");
                return;
            }
            if (Ui.Run(this, () => new AuthService().ChangePassword(Session.CurrentUser, txtNew.Text)))
            {
                Ui.Info(this, "تم تغيير كلمة المرور.");
                DialogResult = DialogResult.OK;
                Close();
            }
        }
    }
}
