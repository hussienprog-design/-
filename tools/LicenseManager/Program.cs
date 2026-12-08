using System;
using System.IO;
using System.Windows.Forms;
using LicenseManager.Forms;
using ParkingSystem.App.UI;
using ParkingSystem.Core.Data;

namespace LicenseManager
{
    /// <summary>
    /// برنامج إدارة اشتراكات العملاء (للبائع فقط).
    /// أول تشغيل: ينشئ قاعدة بيانات العملاء، ويطلب إنشاء مفاتيح التوقيع.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
#if NET5_0_OR_GREATER
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
#endif
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Ui.Error(null, "حدث خطأ غير متوقع:\n" + e.Exception.Message);

            // وضع التصوير للتوثيق: قاعدة تجريبية منفصلة، ثم يخرج
            if (args.Length > 0 && args[0] == "--screenshots")
            {
                ScreenshotMode.Run(ReadConnectionString());
                return;
            }

            try
            {
                Db.ConnectionString = ReadConnectionString();
                ManagerData.Initialize();
            }
            catch (Exception ex)
            {
                Ui.Error(null, "تعذر الاتصال بقاعدة بيانات العملاء.\n\n" + ex.Message +
                               "\n\nتأكد أن SQL Server يعمل، أو عدّل ملف connection.txt بجانب البرنامج.");
                return;
            }

            if (!SigningKeys.Exists)
            {
                using (var keys = new KeysForm(true))
                {
                    keys.ShowDialog();
                }
                if (!SigningKeys.Exists) return;
            }

            Application.Run(new ManagerMainForm());
        }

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
            return "Server=localhost;Database=NaqraLicenses;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=60";
        }
    }
}
