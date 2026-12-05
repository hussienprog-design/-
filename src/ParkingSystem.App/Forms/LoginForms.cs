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
            Text = Brand.ProductName + " - تسجيل الدخول";
            SetFixedSize(940, 560);
            StartPosition = FormStartPosition.CenterScreen;
            MinimizeBox = true;
            Padding = new Padding(0);
            BackColor = Color.White;

            // عمودان: يمين نموذج الدخول، يسار صورة النظام
            var root = Ui.Table(2, 1);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 436));
            Controls.Add(root);

            var art = new PictureBox
            {
                Dock = DockStyle.Fill,
                Image = Brand.CreateLoginPanel(),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Theme.Brand,
                Margin = new Padding(0)
            };
            root.Controls.Add(art, 1, 0);

            var formArea = new Panel { Dock = DockStyle.Fill, Padding = new Padding(56, 48, 56, 32), Margin = new Padding(0), BackColor = Color.White };
            root.Controls.Add(formArea, 0, 0);

            var layout = Ui.Table(1, 9);
            layout.AutoScroll = true;
            formArea.Controls.Add(layout);

            Label welcome = Ui.Label("مرحبًا بك", 24, true);
            Label place = Ui.Label(Session.Settings.BusinessName + "  ·  " + Session.Settings.GateName, 12, false, Theme.Muted);
            place.Margin = new Padding(4, 0, 4, 24);

            txtUsername = Ui.TextBox(15);
            txtPassword = Ui.TextBox(15);
            txtPassword.UseSystemPasswordChar = true;

            RoundButton btnLogin = Ui.Primary("تسجيل الدخول", 15);
            btnLogin.Dock = DockStyle.Fill;
            btnLogin.Height = 56;
            btnLogin.Margin = new Padding(4, 16, 4, 12);
            btnLogin.Click += (s, e) => DoLogin();
            AcceptButton = btnLogin;

            Label license = Ui.Label(Session.License == null ? "" : Session.License.Description, 10, false, Theme.Muted);

            layout.Controls.Add(welcome, 0, 0);
            layout.Controls.Add(place, 0, 1);
            layout.Controls.Add(Ui.Label("اسم المستخدم", 12, false, Theme.Muted), 0, 2);
            layout.Controls.Add(txtUsername, 0, 3);
            layout.Controls.Add(Ui.Label("كلمة المرور", 12, false, Theme.Muted), 0, 4);
            layout.Controls.Add(txtPassword, 0, 5);
            layout.Controls.Add(btnLogin, 0, 6);
            layout.Controls.Add(license, 0, 7);

            Label copyright = Ui.Label(Brand.Copyright, 10, false, Theme.Muted);
            copyright.Margin = new Padding(4, 28, 4, 4);
            layout.Controls.Add(copyright, 0, 8);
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
            SetFixedSize(460, 380);
            StartPosition = FormStartPosition.CenterScreen;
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
