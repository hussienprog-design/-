using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using ParkingSystem.App.Forms;
using ParkingSystem.App.Printing;
using ParkingSystem.Core.Data;
using ParkingSystem.Core.Models;
using ParkingSystem.Core.Services;

namespace Screenshots
{
    /// <summary>
    /// يصوّر كل شاشات النظام وإيصالاته على بيانات مثال، للتوثيق والعرض.
    /// التشغيل: dotnet run --project tools\Screenshots
    /// (اختياري: نص اتصال كأول وسيط، الافتراضي Server=localhost)
    /// لا تحرك الماوس ولا تفتح نوافذ أثناء التصوير (حوالي دقيقة).
    /// </summary>
    internal static class Program
    {
        private const string DemoDatabase = "ParkingDB_Screens";
        private static string outputFolder;
        private static readonly List<string> saved = new List<string>();
        private static readonly List<string> problems = new List<string>();

        [STAThread]
        private static int Main(string[] args)
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var builder = new SqlConnectionStringBuilder(args.Length > 0 ? args[0] : "Server=localhost");
            if (string.IsNullOrEmpty(builder.UserID)) builder.IntegratedSecurity = true;
            builder.TrustServerCertificate = true;
            builder.ConnectTimeout = 60;
            builder.InitialCatalog = DemoDatabase;
            Db.ConnectionString = builder.ConnectionString;

            outputFolder = Path.Combine(FindProjectFolder(), "docs", "screens");
            Directory.CreateDirectory(outputFolder);

            try
            {
                DropDemoDatabase();
                DatabaseInitializer.Initialize();
                Ticket pendingExit = SeedDemoData();
                CaptureScreens(pendingExit);
            }
            catch (Exception ex)
            {
                problems.Add("توقف بسبب خطأ: " + ex);
            }
            finally
            {
                try { DropDemoDatabase(); }
                catch (Exception ex) { problems.Add("تعذر حذف القاعدة التجريبية: " + ex.Message); }
            }

            // ملخص يُحفظ بجانب الصور حتى يقرأه أي أحد بعد التشغيل
            var report = new List<string> { "الصور المحفوظة (" + saved.Count + ") في: " + outputFolder };
            report.AddRange(saved);
            report.Add("");
            report.Add("المشاكل (" + problems.Count + "):");
            report.AddRange(problems);
            File.WriteAllLines(Path.Combine(outputFolder, "_report.txt"), report);
            return problems.Count == 0 ? 0 : 1;
        }

        // =====================================================================
        // بيانات المثال
        // =====================================================================

        /// <summary>يضيف بيانات واقعية، ويرجع تذكرة اللوحة السعودية لعرضها في إيصال الخروج.</summary>
        private static Ticket SeedDemoData()
        {
            var settingsRepo = new SettingsRepository();
            AppSettings settings = settingsRepo.Load();
            settings.BusinessName = "مواقف جامعة العلوم";
            settings.GateName = "البوابة الرئيسية";
            settings.PrintPreview = false;
            settingsRepo.Save(settings);
            Session.Settings = settingsRepo.Load();
            Session.MachineCode = "8CAC-5644-4627-FEAA";
            Session.License = LicenseStatus.Evaluate("", Session.MachineCode, Session.Settings.InstallDate, DateTime.Today);

            var auth = new AuthService();
            auth.Login("admin", "admin123");
            auth.AddUser("ahmed", "أحمد علي", "cash123", Roles.Cashier);

            var parking = new ParkingService();
            var accounting = new AccountingService();

            // خروج مكتمل: نقدي وبطاقة ولوحة سعودية، حتى تظهر أرقام في المحاسبة
            Exit(parking, parking.RegisterEntry("33221", VehicleTypes.All[0]), 150, PaymentMethods.Cash);
            Exit(parking, parking.RegisterEntry("99887", VehicleTypes.All[1]), 75, PaymentMethods.Card);
            Exit(parking, parking.RegisterEntry("XYZ 987", VehicleTypes.All[0], PlateCountries.Saudi), 200, PaymentMethods.Cash);

            // مركبات داخل الموقف الآن
            MoveEntryBack(parking.RegisterEntry("12345", VehicleTypes.All[0]).Id, 40);
            MoveEntryBack(parking.RegisterEntry("45678", VehicleTypes.All[1]).Id, 185);
            MoveEntryBack(parking.RegisterEntry("KW 55", VehicleTypes.All[0], PlateCountries.Other, "الكويت").Id, 20);
            MoveEntryBack(parking.RegisterEntry("7788", VehicleTypes.All[3], PlateCountries.Oman).Id, 300);
            Ticket saudi = parking.RegisterEntry("ABC 1234", VehicleTypes.All[0], PlateCountries.Saudi);
            MoveEntryBack(saudi.Id, 95);

            // الاشتراكات بأنواعها
            accounting.AddSubscription(SubscriptionTypes.Monthly, "123 BBB", "حافظ السقاف", "777123456",
                DateTime.Today.AddDays(-5), DateTime.Today.AddDays(-5).AddMonths(1).AddDays(-1), 250m, PaymentMethods.Cash, null, null);
            accounting.AddSubscription(SubscriptionTypes.Rental, "10000", "علاء عبد الله", "733456789",
                DateTime.Today.AddDays(-2), DateTime.Today.AddDays(-2).AddMonths(3).AddDays(-1), 900m, PaymentMethods.Card, "A12", "موقف المدير");
            accounting.AddSubscription(SubscriptionTypes.Permit, "1000", "ضيف المؤتمر", null,
                DateTime.Today, DateTime.Today.AddDays(2), 0m, PaymentMethods.Cash, null, "مؤتمر الكلية");

            accounting.AddExpense("فاتورة كهرباء", 25m);
            return parking.FindVehicleInside(saudi.Code);
        }

        private static void Exit(ParkingService parking, Ticket ticket, int minutes, string method)
        {
            MoveEntryBack(ticket.Id, minutes);
            Ticket fresh = parking.FindVehicleInside(ticket.Code);
            FeeResult fee = parking.CalculateFee(fresh, DateTime.Now, false);
            parking.CompleteExit(fresh, fee, method, false);
        }

        private static void MoveEntryBack(int ticketId, int minutes)
        {
            Db.Execute("UPDATE dbo.Tickets SET EntryTime = DATEADD(MINUTE, -@m, SYSDATETIME()) WHERE Id = @id",
                       Db.P("@m", minutes), Db.P("@id", ticketId));
        }

        // =====================================================================
        // التصوير
        // =====================================================================

        private static void CaptureScreens(Ticket pendingExit)
        {
            var accounting = new AccountingService();
            var parking = new ParkingService();

            Safe("01-login", () => Shot(new LoginForm(), "01-login"));
            Safe("02-change-password", () => Shot(new ChangePasswordForm(true), "02-change-password"));

            // الشاشة الرئيسية: مركبة سعودية جاهزة للخروج والعميل دفع 20
            Safe("03-main-exit", () =>
            {
                var main = new MainForm();
                Shot(main, "03-main-exit", () =>
                {
                    Call(main, "LookupExit", "#" + pendingExit.Id);
                    Pump(400);
                    var paid = (NumericUpDown)Field(main, "numPaid");
                    paid.Value = 20m;
                    Call(main, "UpdateChange");
                }, keepOpen: false);
            });

            // الشاشة الرئيسية: إدخال لوحة من بلد "أخرى"
            Safe("04-main-other-country", () =>
            {
                var main = new MainForm();
                Shot(main, "04-main-other-country", () =>
                {
                    ((TextBox)Field(main, "txtPlate")).Text = "KW 77";
                    Call(main, "SelectCountry", PlateCountries.Other);
                    ((TextBox)Field(main, "txtCountryName")).Text = "الكويت";
                });
            });

            Safe("05-subscriptions", () => Shot(new SubscriptionsForm(), "05-subscriptions"));
            Safe("06-subscription-details", () =>
            {
                Subscription rental = accounting.GetSubscriptions().Find(s => s.SubscriptionType == SubscriptionTypes.Rental);
                Shot(new SubscriptionDetailsForm(rental), "06-subscription-details");
            });
            Safe("07-accounting", () => Shot(new AccountingForm(), "07-accounting"));
            Safe("08-expense", () => Shot(new ExpenseForm(), "08-expense"));
            Safe("09-shift-close", () => Shot(new ShiftCloseForm(), "09-shift-close"));
            Safe("10-users", () => Shot(new UsersForm(), "10-users"));
            Safe("11-settings", () => Shot(new SettingsForm(), "11-settings"));
            Safe("12-license", () => Shot(new LicenseForm(), "12-license"));

            // الإيصالات كما تُطبع على ورق حراري 80 مم
            AppSettings settings = Session.Settings;
            Safe("r1-entry-ticket", () => SaveReceipt(ReceiptBuilder.EntryTicket(pendingExit, settings), "r1-entry-ticket"));
            Safe("r2-exit-receipt", () =>
            {
                // نكمل الخروج فعليًا حتى يظهر في الإيصال طريقة الدفع واسم الكاشير
                FeeResult fee = parking.CalculateFee(pendingExit, DateTime.Now, false);
                Ticket closed = parking.CompleteExit(pendingExit, fee, PaymentMethods.Cash, false);
                SaveReceipt(ReceiptBuilder.ExitInvoice(closed, fee, settings, 20m), "r2-exit-receipt");
            });
            Safe("r3-subscription-receipt", () =>
            {
                Subscription monthly = accounting.GetSubscriptions().Find(s => s.SubscriptionType == SubscriptionTypes.Monthly);
                SaveReceipt(ReceiptBuilder.SubscriptionReceipt(monthly, settings), "r3-subscription-receipt");
            });
            Safe("r4-shift-report", () =>
                SaveReceipt(ReceiptBuilder.ShiftReport(accounting.GetCurrentShiftSummary(), settings), "r4-shift-report"));
        }

        private static void Safe(string name, Action action)
        {
            try { action(); }
            catch (Exception ex) { problems.Add(name + ": " + ex.Message); }
        }

        /// <summary>يفتح النافذة، ينتظر حتى تكتمل، ثم يصوّرها كما تظهر على الشاشة.</summary>
        private static void Shot(Form form, string name, Action prepare = null, bool keepOpen = false)
        {
            form.StartPosition = FormStartPosition.CenterScreen;
            form.TopMost = true;
            form.Show();
            Pump(1500);
            if (prepare != null)
            {
                prepare();
                Pump(700);
            }
            form.Activate();
            Pump(400);

            Rectangle r = VisibleBounds(form);
            using (var bmp = new Bitmap(r.Width, r.Height))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                }
                Save(bmp, name);
            }

            if (!keepOpen)
            {
                form.Close();
                form.Dispose();
                Pump(300);
            }
        }

        private static void SaveReceipt(List<ReceiptLine> lines, string name)
        {
            using (Bitmap bmp = ThermalPrinter.RenderToImage(lines, 80, 3f))
            {
                Save(bmp, name);
            }
        }

        private static void Save(Bitmap bmp, string name)
        {
            string path = Path.Combine(outputFolder, name + ".png");
            bmp.Save(path, ImageFormat.Png);
            saved.Add(path);
        }

        /// <summary>ينفّذ رسائل الواجهة لفترة حتى ترسم النوافذ نفسها.</summary>
        private static void Pump(int milliseconds)
        {
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < milliseconds)
            {
                Application.DoEvents();
                Thread.Sleep(15);
            }
        }

        // ----- حدود النافذة بدون الإطار الشفاف الذي يضيفه ويندوز 10/11 -----

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT value, int size);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private static Rectangle VisibleBounds(Form form)
        {
            RECT rect;
            const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
            if (DwmGetWindowAttribute(form.Handle, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf(typeof(RECT))) == 0)
                return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            return form.Bounds;
        }

        // ----- الوصول لعناصر داخلية في الشاشة الرئيسية لتجهيز حالة العرض -----

        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private static object Field(object target, string name)
        {
            return target.GetType().GetField(name, Private).GetValue(target);
        }

        private static void Call(object target, string method, params object[] args)
        {
            var types = new Type[args.Length];
            for (int i = 0; i < args.Length; i++) types[i] = args[i].GetType();
            target.GetType().GetMethod(method, Private, null, types, null).Invoke(target, args);
        }

        // =====================================================================

        /// <summary>مجلد المشروع: أول مجلد فوق البرنامج فيه ParkingSystem.sln</summary>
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
