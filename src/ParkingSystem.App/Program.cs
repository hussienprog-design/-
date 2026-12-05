using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using ParkingSystem.App.Forms;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Data;
using ParkingSystem.Core.Services;

namespace ParkingSystem.App
{
    /// <summary>
    /// نقطة بداية البرنامج. الترتيب:
    ///   1) قراءة نص الاتصال من connection.txt
    ///   2) تجهيز قاعدة البيانات (إنشاؤها تلقائيًا أول مرة)
    ///   3) التحقق من الترخيص
    ///   4) شاشة تسجيل الدخول ← الشاشة الرئيسية (وتتكرر عند تسجيل الخروج)
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
#if NET5_0_OR_GREATER
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
#endif
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // أي خطأ غير متوقع يظهر برسالة بدل إغلاق البرنامج فجأة
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            if (!PrepareDatabase()) return;
            if (!CheckLicense()) return;

            // حلقة: تسجيل دخول ← الشاشة الرئيسية ← (تسجيل خروج) ← تسجيل دخول ...
            while (true)
            {
                Session.Clear();
                using (var login = new LoginForm())
                {
                    if (login.ShowDialog() != DialogResult.OK) return;
                }

                if (Session.CurrentUser.MustChangePassword)
                {
                    using (var change = new ChangePasswordForm(true))
                    {
                        if (change.ShowDialog() != DialogResult.OK) continue;
                    }
                }

                var main = new MainForm();
                Application.Run(main);
                if (!main.LogoutRequested) return;
            }
        }

        private static bool PrepareDatabase()
        {
            try
            {
                Db.ConnectionString = ReadConnectionString();
                Cursor.Current = Cursors.WaitCursor;
                DatabaseInitializer.Initialize();
                Session.Settings = new SettingsRepository().Load();
                return true;
            }
            catch (Exception ex)
            {
                Ui.Error(null,
                    "تعذر الاتصال بقاعدة البيانات.\n\n" + ex.Message + "\n\n" +
                    "تأكد من:\n" +
                    "1) أن خدمة SQL Server تعمل على هذا الجهاز.\n" +
                    "2) أن ملف connection.txt بجانب البرنامج يشير إلى SQL Server الصحيح.");
                return false;
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }
        }

        /// <summary>يقرأ أول سطر غير تعليق من connection.txt، أو يستخدم LocalDB إذا لم يوجد الملف.</summary>
        private static string ReadConnectionString()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "connection.txt");
            if (File.Exists(path))
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string text = line.Trim();
                    if (text.Length > 0 && !text.StartsWith("#")) return text;
                }
            }
            return Db.DefaultConnectionString;
        }

        private static bool CheckLicense()
        {
            Session.MachineCode = GetMachineCode();
            RefreshLicense();
            if (Session.License.CanUse) return true;

            using (var form = new LicenseForm())
            {
                form.ShowDialog();
            }
            return Session.License.CanUse;
        }

        public static void RefreshLicense()
        {
            // إذا رجّع أحد تاريخ الجهاز للخلف، نستخدم آخر تاريخ شُغّل فيه البرنامج
            DateTime today = LicenseStatus.EffectiveToday(DateTime.Today, Session.Settings.LastRunDate);
            if (today.ToString("yyyy-MM-dd") != Session.Settings.LastRunDate)
            {
                Session.Settings.LastRunDate = today.ToString("yyyy-MM-dd");
                try { new SettingsRepository().SaveValue("LastRunDate", Session.Settings.LastRunDate); }
                catch { /* لا نمنع التشغيل بسبب هذا */ }
            }

            Session.License = LicenseStatus.Evaluate(Session.Settings.LicenseKey, Session.MachineCode,
                                                     Session.Settings.InstallDate, today);
        }

        /// <summary>
        /// رمز الجهاز: مبني على MachineGuid الخاص بويندوز (ثابت لكل نسخة ويندوز).
        /// </summary>
        public static string GetMachineCode()
        {
            string raw = Environment.MachineName;
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
                {
                    object guid = key == null ? null : key.GetValue("MachineGuid");
                    if (guid != null) raw = guid.ToString();
                }
            }
            catch
            {
                // إذا لم نستطع قراءة الريجستري نستخدم اسم الجهاز
            }
            return LicenseKey.MachineCodeFrom(raw);
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            ShowUnexpected(e.Exception);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            ShowUnexpected(e.ExceptionObject as Exception);
        }

        private static void ShowUnexpected(Exception ex)
        {
            if (ex is BusinessException)
            {
                Ui.Warn(null, ex.Message);
                return;
            }
            Ui.Error(null, "حدث خطأ غير متوقع:\n" + (ex == null ? "" : ex.Message));
        }
    }
}
