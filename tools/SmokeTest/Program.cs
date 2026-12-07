using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Data.SqlClient;
using ParkingSystem.Core.Data;
using ParkingSystem.Core.Models;
using ParkingSystem.Core.Services;

namespace SmokeTest
{
    /// <summary>
    /// فحص شامل لكل عمليات النظام على SQL Server حقيقي:
    /// إنشاء القاعدة، الدخول والخروج، الحسابات، الاشتراكات، المصروفات، الورديات، التقارير، والنسخ الاحتياطي.
    /// يعمل على قاعدة تجريبية منفصلة ويحذفها في النهاية.
    /// </summary>
    internal static class Program
    {
        private const string TestDatabase = "ParkingDB_SmokeTest";
        private static int passed;
        private static int failed;

        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            var builder = new SqlConnectionStringBuilder(args.Length > 0 ? args[0] : "Server=localhost");
            if (string.IsNullOrEmpty(builder.UserID)) builder.IntegratedSecurity = true;
            builder.TrustServerCertificate = true;
            builder.ConnectTimeout = 60;
            builder.InitialCatalog = TestDatabase;
            Db.ConnectionString = builder.ConnectionString;

            Console.WriteLine("=== فحص نظام موقف السيارات على: " + builder.DataSource + " ===\n");

            try
            {
                DropTestDatabase();
                RunAll();
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("✗ توقف الفحص بسبب خطأ: " + ex);
            }
            finally
            {
                try { DropTestDatabase(); Console.WriteLine("\n(تم حذف قاعدة البيانات التجريبية)"); }
                catch (Exception ex) { Console.WriteLine("\nتعذر حذف القاعدة التجريبية: " + ex.Message); }
            }

            Console.WriteLine("\n=== النتيجة: " + passed + " نجح، " + failed + " فشل ===");
            return failed == 0 ? 0 : 1;
        }

        private static void RunAll()
        {
            // ---------------- 1) قاعدة البيانات ----------------
            Check("إنشاء قاعدة البيانات والجداول", () => DatabaseInitializer.Initialize());
            Check("تشغيل التجهيز مرة ثانية بدون أخطاء", () => DatabaseInitializer.Initialize());
            Check("الجداول الستة موجودة", () =>
                Expect(Db.ScalarInt("SELECT COUNT(*) FROM sys.tables WHERE name IN ('Settings','Users','Shifts','Tickets','Expenses','Subscriptions')") == 6,
                       "عدد الجداول غير صحيح"));

            // ---------------- 2) الإعدادات ----------------
            var settingsRepo = new SettingsRepository();
            Check("قراءة الإعدادات الافتراضية", () =>
            {
                AppSettings s = settingsRepo.Load();
                Expect(s.Capacity == 60 && s.FirstHourPrice == 5m && s.InstallDate.Length == 10, "القيم الافتراضية غير صحيحة");
            });
            Check("حفظ الإعدادات وقراءتها", () =>
            {
                AppSettings s = settingsRepo.Load();
                s.GraceMinutes = 0;
                s.BusinessName = "مواقف الفحص";
                settingsRepo.Save(s);
                AppSettings again = settingsRepo.Load();
                Expect(again.GraceMinutes == 0 && again.BusinessName == "مواقف الفحص", "الإعدادات لم تُحفظ");
            });
            Session.Settings = settingsRepo.Load();

            // ---------------- 3) المستخدمون ----------------
            var auth = new AuthService();
            Check("رفض كلمة مرور خاطئة", () => ExpectThrows(() => auth.Login("admin", "wrong")));
            Check("دخول المدير الافتراضي وفتح وردية", () =>
            {
                User u = auth.Login("admin", DatabaseInitializer.DefaultAdminPassword);
                Expect(u.IsAdmin && u.MustChangePassword, "المدير يجب أن يُطلب منه تغيير كلمة المرور");
                Expect(Session.CurrentShift != null, "لم تُفتح وردية");
            });
            Check("تغيير كلمة المرور ثم الدخول بها", () =>
            {
                auth.ChangePassword(Session.CurrentUser, "NewPass123");
                User u = auth.Login("admin", "NewPass123");
                Expect(!u.MustChangePassword, "لم يُلغَ طلب تغيير كلمة المرور");
            });
            Check("إضافة كاشير", () => auth.AddUser("cashier1", "كاشير الفحص", "cash123", Roles.Cashier));
            Check("رفض تكرار اسم المستخدم", () => ExpectThrows(() => auth.AddUser("cashier1", "مكرر", "cash123", Roles.Cashier)));
            Check("منع إيقاف آخر مدير", () =>
            {
                User admin = auth.GetUsers().Find(x => x.Username == "admin");
                admin.Role = Roles.Cashier;
                ExpectThrows(() => auth.UpdateUser(admin));
            });

            var parking = new ParkingService();
            var accounting = new AccountingService();

            // ---------------- 4) الدخول ----------------
            Ticket t1 = null;
            Check("المواقف المتاحة = 60", () => Expect(parking.GetAvailableSpaces() == 60, "العدد غير صحيح"));
            Check("تسجيل دخول مركبة", () =>
            {
                t1 = parking.RegisterEntry("123abc", VehicleTypes.All[0]);
                Expect(t1.Id > 0 && t1.PlateNumber == "123 ABC", "اللوحة: " + t1.PlateNumber);
            });
            Check("المواقف المتاحة = 59", () => Expect(parking.GetAvailableSpaces() == 59, "العدد غير صحيح"));
            Check("رفض دخول نفس اللوحة بصيغة مختلفة", () => ExpectThrows(() => parking.RegisterEntry("123 ABC", VehicleTypes.All[0])));
            Check("البحث باللوحة", () => Expect(parking.FindVehicleInside("١٢٣ abc").Id == t1.Id, "لم يجد المركبة"));
            Check("البحث برمز QR التذكرة", () => Expect(parking.FindVehicleInside(t1.Code).Id == t1.Id, "لم يجد التذكرة"));

            // ---------------- 5) الخروج والدفع ----------------
            Check("حساب ساعتين ونصف = 15 ر.ي", () =>
            {
                MoveEntryBack(t1.Id, 152);
                Ticket fresh = parking.FindVehicleInside(t1.Code);
                FeeResult fee = parking.CalculateFee(fresh, DateTime.Now, false);
                Expect(fee.Total == 15m, "المبلغ: " + fee.Total);
                Ticket closed = parking.CompleteExit(fresh, fee, PaymentMethods.Cash, false);
                Expect(!closed.IsInside && closed.Amount == 15m && closed.PaymentMethod == PaymentMethods.Cash, "لم يُحفظ الخروج");
                ExpectThrows(() => parking.CompleteExit(fresh, fee, PaymentMethods.Cash, false));
            });
            Check("المواقف المتاحة رجعت 60", () => Expect(parking.GetAvailableSpaces() == 60, "العدد غير صحيح"));

            Check("تذكرة مفقودة بالبطاقة = 55 ر.ي", () =>
            {
                Ticket t2 = parking.RegisterEntry("4567 أ ب ج", VehicleTypes.All[1]);
                MoveEntryBack(t2.Id, 30);
                Ticket fresh = parking.FindVehicleInside(t2.Code);
                FeeResult fee = parking.CalculateFee(fresh, DateTime.Now, true);
                Expect(fee.Total == 55m, "المبلغ: " + fee.Total);
                parking.CompleteExit(fresh, fee, PaymentMethods.Card, true);
            });

            // ---------------- 6) الاشتراكات ----------------
            Check("اشتراك شهري ثم خروج المشترك مجانًا", () =>
            {
                Subscription sub = accounting.AddSubscription("777 xyz", "عميل مشترك", "0500000000",
                    DateTime.Today, DateTime.Today.AddMonths(1).AddDays(-1), 250m, PaymentMethods.Cash);
                Expect(sub.Amount == 250m, "مبلغ الاشتراك غير صحيح: " + sub.Amount);

                Ticket t3 = parking.RegisterEntry("777XYZ", VehicleTypes.All[0]);
                MoveEntryBack(t3.Id, 300);
                Ticket fresh = parking.FindVehicleInside(t3.Code);
                FeeResult fee = parking.CalculateFee(fresh, DateTime.Now, false);
                Expect(fee.IsSubscriber && fee.Total == 0m, "المشترك يجب ألا يدفع");
                Ticket closed = parking.CompleteExit(fresh, fee, PaymentMethods.Cash, false);
                Expect(closed.PaymentMethod == PaymentMethods.Subscription, "طريقة الدفع: " + closed.PaymentMethod);
            });

            // ---------------- 6ب) اللوحات غير اليمنية ----------------
            Check("لوحة سعودية ولوحة يمنية بنفس الرقم", () =>
            {
                Ticket sa = parking.RegisterEntry("abc 1234", VehicleTypes.All[0], PlateCountries.Saudi);
                Expect(sa.PlateCountry == PlateCountries.Saudi, "البلد: " + sa.PlateCountry);
                Expect(sa.PlateDisplay == "ABC 1234 (سعودية)", "العرض: " + sa.PlateDisplay);

                Ticket ye = parking.RegisterEntry("ABC1234", VehicleTypes.All[0]);
                Expect(ye.PlateCountry == PlateCountries.Yemen && ye.PlateDisplay == "ABC 1234", "اليمنية: " + ye.PlateDisplay);

                // نفس اللوحة ونفس البلد = مكررة
                ExpectThrows(() => parking.RegisterEntry("ABC 1234", VehicleTypes.All[0], PlateCountries.Saudi));

                // رقمان متطابقان من بلدين: لازم يُحدَّد البلد
                ExpectThrows(() => parking.FindVehicleInside("ABC 1234"));
                Expect(parking.FindVehicleInside("ABC 1234", PlateCountries.Saudi).Id == sa.Id, "لم يجد السعودية");
                Expect(parking.FindVehicleInside("ABC 1234", PlateCountries.Yemen).Id == ye.Id, "لم يجد اليمنية");
                ExpectThrows(() => parking.FindVehicleInside("ABC 1234", PlateCountries.Oman));

                parking.CancelTicket(ye);
                // بقيت مركبة واحدة بهذا الرقم: تخرج حتى لو كان البلد المختار يمنية
                Expect(parking.FindVehicleInside("ABC 1234", PlateCountries.Yemen).Id == sa.Id, "لم يجد الوحيدة");

                // "أخرى" تحتاج اسم البلد
                ExpectThrows(() => parking.RegisterEntry("KW 55", VehicleTypes.All[0], PlateCountries.Other, "  "));
                Ticket other = parking.RegisterEntry("KW 55", VehicleTypes.All[0], PlateCountries.Other, " الكويت ");
                Expect(other.PlateDisplay == "KW 55 (الكويت)", "أخرى: " + other.PlateDisplay);
                parking.CancelTicket(other);

                List<Ticket> inside = parking.GetVehiclesInside();
                Expect(inside.Exists(x => x.Id == sa.Id && x.PlateCountry == PlateCountries.Saudi), "البلد لم يُحفظ");
                parking.CancelTicket(sa);
            });

            // ---------------- 7) الإلغاء والسعة ----------------
            Check("إلغاء تذكرة بالخطأ (مدير)", () =>
            {
                Ticket t4 = parking.RegisterEntry("999 ERR", VehicleTypes.All[0]);
                parking.CancelTicket(t4);
                ExpectThrows(() => parking.FindVehicleInside(t4.Code));
            });
            Check("رفض الدخول عند امتلاء الموقف", () =>
            {
                int original = Session.Settings.Capacity;
                Session.Settings.Capacity = 1;
                try
                {
                    Ticket full = parking.RegisterEntry("1 FULL", VehicleTypes.All[0]);
                    ExpectThrows(() => parking.RegisterEntry("2 FULL", VehicleTypes.All[0]));
                    parking.CancelTicket(full);
                }
                finally
                {
                    Session.Settings.Capacity = original;
                }
            });

            // ---------------- 8) المصروفات والوردية ----------------
            Check("تسجيل مصروف", () => accounting.AddExpense("ورق طابعة", 25m));
            Check("رفض مصروف بدون مبلغ", () => ExpectThrows(() => accounting.AddExpense("خطأ", 0m)));
            Check("ملخص الوردية: نقدي 265، بطاقة 55، مصروف 25، المفروض 240", () =>
            {
                ShiftSummary sum = accounting.GetCurrentShiftSummary();
                Expect(sum.CashIncome == 265m && sum.CardIncome == 55m && sum.CashExpenses == 25m && sum.ExpectedCash == 240m,
                       "نقدي " + sum.CashIncome + " بطاقة " + sum.CardIncome + " مصروف " + sum.CashExpenses);
            });

            // ---------------- 9) التقارير ----------------
            Check("ملخص اليوم في المحاسبة", () =>
            {
                PeriodSummary p = accounting.GetPeriodSummary(DateTime.Today, DateTime.Today.AddDays(1));
                Expect(p.TicketsIncome == 70m && p.SubscriptionsIncome == 250m && p.Expenses == 25m && p.Net == 295m,
                       "تذاكر " + p.TicketsIncome + " اشتراكات " + p.SubscriptionsIncome + " مصروفات " + p.Expenses);
                Expect(p.CashIncome == 265m && p.CardIncome == 55m, "نقدي/بطاقة غير صحيح");
                // تذكرتا اللوحات الأجنبية أُلغيتا، فلا تُحسبان
                Expect(p.ForeignCount == 0 && p.ForeignIncome == 0m, "غير يمنية: " + p.ForeignCount);
            });
            Check("حركة الصندوق = 4 حركات", () =>
            {
                List<CashMovement> moves = accounting.GetMovements(DateTime.Today, DateTime.Today.AddDays(1));
                Expect(moves.Count == 4, "عدد الحركات: " + moves.Count);
            });
            Check("بناء محتوى الإيصالات", () =>
            {
                Ticket last = new TicketRepository().GetById(t1.Id);
                FeeResult fee = PricingCalculator.Calculate(last.EntryTime, last.ExitTime.Value, Session.Settings.ToPricingRules(), false, false);
                Expect(ReceiptBuilder.EntryTicket(last, Session.Settings).Count > 5, "تذكرة الدخول فارغة");
                Expect(ReceiptBuilder.ExitInvoice(last, fee, Session.Settings).Count > 5, "الفاتورة فارغة");
            });
            Check("إقفال الوردية بدون فرق", () =>
            {
                ShiftSummary closed = accounting.CloseCurrentShift(240m, "فحص");
                Expect(closed.Shift.EndTime.HasValue && closed.Shift.Difference == 0m, "الفرق: " + closed.Shift.Difference);
                Expect(ReceiptBuilder.ShiftReport(closed, Session.Settings).Count > 5, "تقرير الوردية فارغ");
                ExpectThrows(() => accounting.CloseCurrentShift(240m, "مرة ثانية"));
            });
            Check("سجل الورديات المقفلة", () =>
                Expect(accounting.GetClosedShifts(DateTime.Today, DateTime.Today.AddDays(1)).Count == 1, "لم تظهر الوردية"));

            // ---------------- 10) إيجار المواقف والتصاريح ----------------
            Check("رفض إيجار موقف بدون رقم الموقف", () => ExpectThrows(() =>
                accounting.AddSubscription(SubscriptionTypes.Rental, "555 RNT", "مستأجر", "", DateTime.Today,
                                           DateTime.Today.AddMonths(1), 300m, PaymentMethods.Cash, "", null)));
            Check("إيجار موقف ثابت يحجز موقفًا من المتاح", () =>
            {
                int before = parking.GetAvailableSpaces();
                Subscription rent = accounting.AddSubscription(SubscriptionTypes.Rental, "555rnt", "مستأجر الفحص", "",
                    DateTime.Today, DateTime.Today.AddMonths(1).AddDays(-1), 300m, PaymentMethods.Card, "A1", "موقف أمامي");
                Expect(rent.SubscriptionType == SubscriptionTypes.Rental && rent.SpotNumber == "A1", "لم يُحفظ النوع أو رقم الموقف");
                Expect(parking.GetAvailableSpaces() == before - 1, "المتاح لم ينقص: " + parking.GetAvailableSpaces());
            });
            Check("المستأجر يدخل حتى لو الموقف ممتلئ، ويخرج بدون رسوم", () =>
            {
                int original = Session.Settings.Capacity;
                Session.Settings.Capacity = 1;   // الموقف الوحيد محجوز للمستأجر
                try
                {
                    Expect(parking.GetAvailableSpaces() == 0, "المتاح يجب أن يكون صفرًا");
                    ExpectThrows(() => parking.RegisterEntry("3 FULL", VehicleTypes.All[0]));
                    Ticket rt = parking.RegisterEntry("555 RNT", VehicleTypes.All[0]);
                    FeeResult fee = parking.CalculateFee(rt, DateTime.Now.AddHours(3), false);
                    Expect(fee.IsSubscriber && fee.SubscriptionType == SubscriptionTypes.Rental && fee.Total == 0m, "المستأجر يجب ألا يدفع");
                    Ticket closed = parking.CompleteExit(rt, fee, PaymentMethods.Cash, false);
                    Expect(closed.PaymentMethod == PaymentMethods.Subscription, "طريقة الدفع: " + closed.PaymentMethod);
                }
                finally
                {
                    Session.Settings.Capacity = original;
                }
            });
            Check("تصريح مجاني لزبون", () =>
            {
                Subscription permit = accounting.AddSubscription(SubscriptionTypes.Permit, "888 PRM", "زبون", "", DateTime.Today,
                                                                 DateTime.Today.AddDays(2), 0m, PaymentMethods.Cash, null, "ضيف المدير");
                Expect(permit.Amount == 0m && permit.PaymentMethod == PaymentMethods.Free, "التصريح المجاني: " + permit.PaymentMethod);
                Ticket pt = parking.RegisterEntry("888PRM", VehicleTypes.All[0]);
                FeeResult fee = parking.CalculateFee(pt, DateTime.Now.AddHours(5), false);
                Expect(fee.Total == 0m && fee.SubscriptionType == SubscriptionTypes.Permit, "صاحب التصريح يجب ألا يدفع");
                parking.CompleteExit(pt, fee, PaymentMethods.Cash, false);
                Expect(ReceiptBuilder.SubscriptionReceipt(permit, Session.Settings).Count > 5, "إيصال التصريح فارغ");
            });
            Check("فاتورة نقدية فيها المدفوع والباقي", () =>
            {
                Ticket last = new TicketRepository().GetById(t1.Id);
                FeeResult fee = PricingCalculator.Calculate(last.EntryTime, last.ExitTime.Value, Session.Settings.ToPricingRules(), false, false);
                List<ReceiptLine> lines = ReceiptBuilder.ExitInvoice(last, fee, Session.Settings, 20m);
                Expect(lines.Exists(l => l.Text == "الباقي" && l.Value.StartsWith("5.00")), "سطر الباقي غير صحيح");
            });

            // ---------------- 11) النسخ الاحتياطي ----------------
            string backupFile = null;
            Check("نسخة احتياطية في المجلد الافتراضي لـ SQL Server", () =>
            {
                backupFile = new BackupRepository().Backup("");
                Expect(Db.ScalarInt("SELECT COUNT(*) FROM msdb.dbo.backupset WHERE database_name = @db",
                                    Db.P("@db", TestDatabase)) > 0, "لم تُسجل النسخة");
                Expect(new BackupRepository().GetRecentBackups().Count > 0, "قائمة النسخ للاستعادة فارغة");
            });
            Check("الاستعادة من النسخة", () =>
            {
                if (backupFile == null) throw new Exception("لا توجد نسخة");
                Db.Execute("DELETE FROM dbo.Expenses");
                new BackupRepository().Restore(backupFile);
                Expect(Db.ScalarInt("SELECT COUNT(*) FROM dbo.Expenses") == 1, "البيانات لم ترجع بعد الاستعادة");
            });
        }

        // ------------------------------------------------------------------

        /// <summary>يرجع وقت دخول التذكرة للخلف (لتجربة الحساب بدون انتظار).</summary>
        private static void MoveEntryBack(int ticketId, int minutes)
        {
            Db.Execute("UPDATE dbo.Tickets SET EntryTime = DATEADD(MINUTE, -@m, SYSDATETIME()) WHERE Id = @id",
                       Db.P("@m", minutes), Db.P("@id", ticketId));
        }

        private static void DropTestDatabase()
        {
            SqlConnection.ClearAllPools();
            var builder = new SqlConnectionStringBuilder(Db.ConnectionString) { InitialCatalog = "master" };
            using (var connection = new SqlConnection(builder.ConnectionString))
            {
                connection.Open();
                string sql = "IF DB_ID('" + TestDatabase + "') IS NOT NULL BEGIN " +
                             "ALTER DATABASE [" + TestDatabase + "] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
                             "DROP DATABASE [" + TestDatabase + "]; END";
                using (var command = new SqlCommand(sql, connection)) command.ExecuteNonQuery();
            }
        }

        private static void Check(string name, Action action)
        {
            try
            {
                action();
                passed++;
                Console.WriteLine("✓ " + name);
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("✗ " + name + "\n    السبب: " + ex.Message);
            }
        }

        private static void Expect(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void ExpectThrows(Action action)
        {
            try
            {
                action();
            }
            catch (BusinessException)
            {
                return;
            }
            throw new Exception("كان المتوقع رفض العملية برسالة للمستخدم، لكنها نجحت");
        }
    }
}
