using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using LicenseManager.Forms;
using Microsoft.Data.SqlClient;
using ParkingSystem.Core.Data;

namespace LicenseManager
{
    /// <summary>
    /// تصوير شاشات برنامج إدارة الاشتراكات (للتوثيق فقط).
    /// التشغيل: dotnet run --project tools\LicenseManager -- --screenshots
    /// يعمل على قاعدة تجريبية منفصلة (NaqraLicenses_Screens) فيها عملاء مثال، ثم يحذفها.
    /// لا يلمس قاعدة العملاء الحقيقية، ولا ينشئ ولا يغيّر مفاتيح التوقيع.
    /// الصور تُحفظ في docs\screens داخل مجلد المشروع.
    /// </summary>
    internal static class ScreenshotMode
    {
        private const string DemoDatabase = "NaqraLicenses_Screens";
        private static string outputFolder;
        private static readonly List<string> report = new List<string>();

        public static int Run(string realConnectionString)
        {
            var builder = new SqlConnectionStringBuilder(realConnectionString) { InitialCatalog = DemoDatabase };
            Db.ConnectionString = builder.ConnectionString;
            outputFolder = Path.Combine(FindProjectFolder(), "docs", "screens");
            Directory.CreateDirectory(outputFolder);

            try
            {
                DropDemoDatabase();
                ManagerData.Initialize();
                Customer main = Seed();
                Capture(main);
            }
            catch (Exception ex)
            {
                report.Add("توقف بسبب خطأ: " + ex);
            }
            finally
            {
                try { DropDemoDatabase(); }
                catch (Exception ex) { report.Add("تعذر حذف القاعدة التجريبية: " + ex.Message); }
            }

            File.WriteAllLines(Path.Combine(outputFolder, "_report-manager.txt"), report);
            return 0;
        }

        /// <summary>أربعة عملاء بحالات مختلفة: ساري، ينتهي قريبًا، منتهي، لم يُفعَّل.</summary>
        private static Customer Seed()
        {
            var university = NewCustomer("مواقف جامعة العلوم", "777123456", "صنعاء", "8CAC-5644-4627-FEAA", 200m);
            var hospital = NewCustomer("مواقف مستشفى الأمل", "733222111", "عدن", "3F2A-91BC-0D44-7E10", 150m);
            var port = NewCustomer("مواقف الميناء", "711555444", "الحديدة", "A1B2-C3D4-E5F6-0718", 150m);
            NewCustomer("مواقف مول المدينة", "770999888", "تعز", "9D8C-7B6A-5F4E-3D2C", 250m);

            if (!SigningKeys.Exists)
            {
                report.Add("لا يوجد مفتاح خاص على هذا الجهاز، فصُوّرت الشاشات بدون تجديدات.");
                return university;
            }

            ManagerData.Renew(university, 1, 200m, "الدفعة الأولى");
            ManagerData.Renew(university, 2, 400m, "تحويل بنكي");
            ManagerData.Renew(hospital, 1, 150m, null);
            ManagerData.Renew(port, 1, 150m, null);

            // تواريخ للعرض: المستشفى ينتهي بعد 4 أيام، والميناء انتهى قبل 5 أيام
            SetExpiry(hospital.Id, DateTime.Today.AddDays(3));
            SetExpiry(port.Id, DateTime.Today.AddDays(-5));
            return university;
        }

        private static Customer NewCustomer(string name, string phone, string location, string machine, decimal price)
        {
            var c = new Customer
            {
                Name = name, Phone = phone, Location = location, MachineCode = machine,
                MonthlyPrice = price, IsActive = true
            };
            ManagerData.SaveCustomer(c);
            return c;
        }

        private static void SetExpiry(int customerId, DateTime expiry)
        {
            Db.Execute("UPDATE dbo.Customers SET ExpiryDate = @d WHERE Id = @id",
                       Db.P("@d", expiry.Date), Db.P("@id", customerId));
        }

        private static void Capture(Customer customer)
        {
            Safe(() => Shot(new ManagerMainForm(), "m1-manager-main"));
            Safe(() => Shot(new CustomerForm(customer), "m2-customer"));
            Safe(() => Shot(new RenewForm(customer), "m3-renew"));
            Safe(() =>
            {
                List<Renewal> renewals = ManagerData.GetRenewals(customer.Id);
                if (renewals.Count > 0)
                    Shot(new RenewResultForm(customer, renewals[0]), "m4-renew-result");
            });
            Safe(() =>
            {
                if (SigningKeys.Exists) Shot(new KeysForm(false), "m5-signing-keys");
            });
        }

        private static void Safe(Action action)
        {
            try { action(); }
            catch (Exception ex) { report.Add(ex.Message); }
        }

        // ----------------------------------------------------------------- التصوير

        private static void Shot(Form form, string name)
        {
            form.StartPosition = FormStartPosition.CenterScreen;
            form.TopMost = true;
            form.Show();
            Pump(1500);
            form.Activate();
            Pump(400);

            Rectangle r = VisibleBounds(form);
            using (var bmp = new Bitmap(r.Width, r.Height))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                    g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                string path = Path.Combine(outputFolder, name + ".png");
                bmp.Save(path, ImageFormat.Png);
                report.Add(path);
            }
            form.Close();
            form.Dispose();
            Pump(300);
        }

        private static void Pump(int milliseconds)
        {
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < milliseconds)
            {
                Application.DoEvents();
                Thread.Sleep(15);
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT value, int size);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private static Rectangle VisibleBounds(Form form)
        {
            RECT rect;
            if (DwmGetWindowAttribute(form.Handle, 9, out rect, Marshal.SizeOf(typeof(RECT))) == 0)
                return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            return form.Bounds;
        }

        // ----------------------------------------------------------------- مساعدات

        private static string FindProjectFolder()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ParkingSystem.sln"))) return dir.FullName;
                dir = dir.Parent;
            }
            return Environment.CurrentDirectory;
        }

        private static void DropDemoDatabase()
        {
            SqlConnection.ClearAllPools();
            var builder = new SqlConnectionStringBuilder(Db.ConnectionString) { InitialCatalog = "master" };
            using (var connection = new SqlConnection(builder.ConnectionString))
            {
                connection.Open();
                string sql = "IF DB_ID('" + DemoDatabase + "') IS NOT NULL BEGIN " +
                             "ALTER DATABASE [" + DemoDatabase + "] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
                             "DROP DATABASE [" + DemoDatabase + "]; END";
                using (var command = new SqlCommand(sql, connection)) command.ExecuteNonQuery();
            }
        }
    }
}
