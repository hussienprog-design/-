using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Models;
using ParkingSystem.Core.Services;

namespace ParkingSystem.App.Forms
{
    /// <summary>إدارة المستخدمين والصلاحيات (للمدير فقط).</summary>
    public class UsersForm : BaseForm
    {
        private readonly AuthService auth = new AuthService();
        private readonly DataGridView grid;
        private readonly TextBox txtUsername, txtFullName, txtPassword;
        private readonly ComboBox cmbRole;
        private readonly CheckBox chkActive;
        private readonly Label lblMode;
        private readonly RoundButton btnReset;

        private List<User> users = new List<User>();
        private User editing; // null = إضافة مستخدم جديد

        public UsersForm()
        {
            Text = "المستخدمون والصلاحيات";
            ClientSize = new Size(1000, 600);
            MinimumSize = new Size(860, 520);
            Padding = new Padding(20);

            var root = Ui.Table(2, 1);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            Controls.Add(root);

            // الجدول (يمين)
            var listCard = new CardPanel { Dock = DockStyle.Fill };
            grid = Ui.Grid();
            grid.Columns.Add(Ui.Column("Username", "اسم المستخدم"));
            grid.Columns.Add(Ui.Column("FullName", "الاسم", 140));
            grid.Columns.Add(Ui.Column("Role", "الصلاحية", 80));
            grid.Columns.Add(Ui.Column("Active", "الحالة", 70));
            grid.SelectionChanged += (s, e) => OnSelectionChanged();
            listCard.Controls.Add(grid);
            root.Controls.Add(listCard, 0, 0);

            // نموذج الإضافة والتعديل (يسار)
            var formCard = new CardPanel { Dock = DockStyle.Fill, AutoScroll = true };
            var stack = Ui.Table(1, 4);
            stack.Dock = DockStyle.Top;
            stack.AutoSize = true;

            lblMode = Ui.Heading("مستخدم جديد");
            TableLayoutPanel f = Ui.FormGrid(140);
            txtUsername = Ui.TextBox();
            txtUsername.RightToLeft = RightToLeft.No;
            txtFullName = Ui.TextBox();
            cmbRole = Ui.Combo("كاشير", "مدير");
            chkActive = Ui.Check("الحساب نشط");
            chkActive.Checked = true;
            txtPassword = Ui.TextBox();
            txtPassword.UseSystemPasswordChar = true;

            Ui.AddField(f, "اسم المستخدم", txtUsername);
            Ui.AddField(f, "الاسم الكامل", txtFullName);
            Ui.AddField(f, "الصلاحية", cmbRole);
            Ui.AddField(f, "", chkActive);
            Ui.AddField(f, "كلمة المرور", txtPassword);

            Label hint = Ui.Label("المدير: كل الصلاحيات.\nالكاشير: البوابة، المصروفات، الاشتراكات، وإقفال ورديته فقط.", 10, false, Theme.Muted);

            var buttons = Ui.Row();
            RoundButton btnNew = Ui.Secondary("جديد");
            btnNew.Click += (s, e) => StartNew();
            RoundButton btnSave = Ui.Primary("حفظ");
            btnSave.Click += (s, e) => Save();
            btnReset = Ui.Secondary("تعيين كلمة مرور جديدة");
            btnReset.Click += (s, e) => ResetPassword();
            buttons.Controls.Add(btnSave);
            buttons.Controls.Add(btnNew);
            buttons.Controls.Add(btnReset);

            stack.Controls.Add(lblMode, 0, 0);
            stack.Controls.Add(f, 0, 1);
            stack.Controls.Add(hint, 0, 2);
            stack.Controls.Add(buttons, 0, 3);
            for (int i = 0; i < 4; i++) stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            formCard.Controls.Add(stack);
            root.Controls.Add(formCard, 1, 0);

            Load += (s, e) => { LoadUsers(); StartNew(); };
        }

        private void LoadUsers()
        {
            Ui.Run(this, () =>
            {
                users = auth.GetUsers();
                grid.Rows.Clear();
                foreach (User u in users)
                {
                    grid.Rows.Add(u.Username, u.FullName, Roles.ToArabic(u.Role), u.IsActive ? "نشط" : "موقوف");
                }
                grid.ClearSelection();
            });
        }

        private void OnSelectionChanged()
        {
            if (grid.CurrentRow == null || !grid.CurrentRow.Selected) return;
            int index = grid.CurrentRow.Index;
            if (index < 0 || index >= users.Count) return;

            editing = users[index];
            lblMode.Text = "تعديل: " + editing.Username;
            txtUsername.Text = editing.Username;
            txtUsername.ReadOnly = true;
            txtFullName.Text = editing.FullName;
            cmbRole.SelectedIndex = editing.IsAdmin ? 1 : 0;
            chkActive.Checked = editing.IsActive;
            txtPassword.Text = "";
            btnReset.Enabled = true;
        }

        private void StartNew()
        {
            editing = null;
            grid.ClearSelection();
            lblMode.Text = "مستخدم جديد";
            txtUsername.Text = "";
            txtUsername.ReadOnly = false;
            txtFullName.Text = "";
            cmbRole.SelectedIndex = 0;
            chkActive.Checked = true;
            txtPassword.Text = "";
            btnReset.Enabled = false;
            txtUsername.Focus();
        }

        private string SelectedRole()
        {
            return cmbRole.SelectedIndex == 1 ? Roles.Admin : Roles.Cashier;
        }

        private void Save()
        {
            bool ok;
            if (editing == null)
            {
                ok = Ui.Run(this, () => auth.AddUser(txtUsername.Text, txtFullName.Text, txtPassword.Text, SelectedRole()));
            }
            else
            {
                var updated = new User
                {
                    Id = editing.Id,
                    Username = editing.Username,
                    FullName = txtFullName.Text.Trim(),
                    Role = SelectedRole(),
                    IsActive = chkActive.Checked
                };
                ok = Ui.Run(this, () => auth.UpdateUser(updated));
            }

            if (ok)
            {
                Ui.Info(this, "تم الحفظ.");
                LoadUsers();
                StartNew();
            }
        }

        private void ResetPassword()
        {
            if (editing == null) return;
            if (Ui.Run(this, () => auth.ResetPassword(editing, txtPassword.Text)))
            {
                Ui.Info(this, "تم تعيين كلمة المرور. سيُطلب من المستخدم تغييرها عند أول دخول.");
                txtPassword.Text = "";
            }
        }
    }
}
