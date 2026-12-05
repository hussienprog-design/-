using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using ParkingSystem.Core.Data;
using ParkingSystem.Core.Services;

namespace LicenseManager
{
    /// <summary>عميل اشترى النظام (جهاز واحد = عميل واحد).</summary>
    public class Customer
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Phone { get; set; }
        public string Location { get; set; }
        public string MachineCode { get; set; }
        public decimal MonthlyPrice { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public string Notes { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>الأيام المتبقية (null = لم يُجدَّد أبدًا، سالب = منتهي).</summary>
        public int? DaysLeft
        {
            get { return ExpiryDate.HasValue ? (int)(ExpiryDate.Value.Date - DateTime.Today).TotalDays + 1 : (int?)null; }
        }

        public string StatusText
        {
            get
            {
                if (!IsActive) return "موقوف";
                if (!DaysLeft.HasValue) return "لم يُفعَّل";
                if (DaysLeft.Value <= 0) return "منتهي";
                if (DaysLeft.Value <= LicenseKey.WarningDays) return "ينتهي قريبًا";
                return "ساري";
            }
        }
    }

    /// <summary>عملية تجديد (= دفعة من العميل + مفتاح تجديد).</summary>
    public class Renewal
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public int Months { get; set; }
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public decimal Amount { get; set; }
        public string LicenseKey { get; set; }
        public string Notes { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>قاعدة بيانات العملاء والتجديدات (NaqraLicenses).</summary>
    public static class ManagerData
    {
        private const string SchemaSql =
            @"IF OBJECT_ID(N'dbo.Customers', N'U') IS NULL
              BEGIN
                  CREATE TABLE dbo.Customers
                  (
                      Id           INT IDENTITY(1,1) PRIMARY KEY,
                      Name         NVARCHAR(100) NOT NULL,
                      Phone        NVARCHAR(30)  NULL,
                      Location     NVARCHAR(100) NULL,
                      MachineCode  NVARCHAR(30)  NOT NULL,
                      MonthlyPrice DECIMAL(12,2) NOT NULL DEFAULT 0,
                      ExpiryDate   DATE          NULL,
                      Notes        NVARCHAR(300) NULL,
                      IsActive     BIT           NOT NULL DEFAULT 1,
                      CreatedAt    DATETIME2     NOT NULL DEFAULT SYSDATETIME(),
                      CONSTRAINT UQ_Customers_Machine UNIQUE (MachineCode)
                  );
              END;
              IF OBJECT_ID(N'dbo.Renewals', N'U') IS NULL
              BEGIN
                  CREATE TABLE dbo.Renewals
                  (
                      Id         INT IDENTITY(1,1) PRIMARY KEY,
                      CustomerId INT           NOT NULL REFERENCES dbo.Customers(Id),
                      Months     INT           NOT NULL,
                      FromDate   DATE          NOT NULL,
                      ToDate     DATE          NOT NULL,
                      Amount     DECIMAL(12,2) NOT NULL,
                      LicenseKey NVARCHAR(400) NOT NULL,
                      Notes      NVARCHAR(200) NULL,
                      CreatedAt  DATETIME2     NOT NULL DEFAULT SYSDATETIME()
                  );
              END;";

        public const string SelectCustomersSql =
            @"SELECT Id, Name, Phone, Location, MachineCode, MonthlyPrice, ExpiryDate, Notes, IsActive, CreatedAt
              FROM dbo.Customers
              ORDER BY CASE WHEN ExpiryDate IS NULL THEN 1 ELSE 0 END, ExpiryDate, Name";

        public const string InsertCustomerSql =
            @"INSERT INTO dbo.Customers (Name, Phone, Location, MachineCode, MonthlyPrice, Notes, IsActive)
              OUTPUT INSERTED.Id
              VALUES (@name, @phone, @location, @machine, @price, @notes, @active)";

        public const string UpdateCustomerSql =
            @"UPDATE dbo.Customers
              SET Name = @name, Phone = @phone, Location = @location, MachineCode = @machine,
                  MonthlyPrice = @price, Notes = @notes, IsActive = @active
              WHERE Id = @id";

        public const string MachineExistsSql =
            "SELECT COUNT(*) FROM dbo.Customers WHERE MachineCode = @machine AND Id <> @id";

        public const string InsertRenewalSql =
            @"INSERT INTO dbo.Renewals (CustomerId, Months, FromDate, ToDate, Amount, LicenseKey, Notes)
              VALUES (@customerId, @months, @from, @to, @amount, @key, @notes);
              UPDATE dbo.Customers SET ExpiryDate = @to WHERE Id = @customerId;";

        public const string SelectRenewalsSql =
            @"SELECT Id, CustomerId, Months, FromDate, ToDate, Amount, LicenseKey, Notes, CreatedAt
              FROM dbo.Renewals WHERE CustomerId = @customerId ORDER BY Id DESC";

        public const string IncomeSinceSql = "SELECT ISNULL(SUM(Amount), 0) FROM dbo.Renewals WHERE CreatedAt >= @from";

        private static readonly Regex MachinePattern = new Regex("^[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}-[0-9A-F]{4}$");

        // ------------------------------------------------------------------

        public static void Initialize()
        {
            var builder = new SqlConnectionStringBuilder(Db.ConnectionString);
            string dbName = builder.InitialCatalog;
            if (!Regex.IsMatch(dbName, "^[A-Za-z0-9_]+$")) throw new InvalidOperationException("اسم قاعدة البيانات غير صالح.");

            builder.InitialCatalog = "master";
            using (var connection = new SqlConnection(builder.ConnectionString))
            {
                connection.Open();
                using (var command = new SqlCommand("IF DB_ID(@name) IS NULL CREATE DATABASE [" + dbName + "]", connection))
                {
                    command.Parameters.AddWithValue("@name", dbName);
                    command.CommandTimeout = 120;
                    command.ExecuteNonQuery();
                }
            }
            Db.Execute(SchemaSql);
        }

        public static List<Customer> GetCustomers()
        {
            return Db.Query(SelectCustomersSql, r => new Customer
            {
                Id = Db.GetInt(r, "Id"),
                Name = Db.GetString(r, "Name"),
                Phone = Db.GetString(r, "Phone"),
                Location = Db.GetString(r, "Location"),
                MachineCode = Db.GetString(r, "MachineCode"),
                MonthlyPrice = Db.GetDecimal(r, "MonthlyPrice"),
                ExpiryDate = Db.GetNullableDateTime(r, "ExpiryDate"),
                Notes = Db.GetString(r, "Notes"),
                IsActive = Db.GetBool(r, "IsActive"),
                CreatedAt = Db.GetDateTime(r, "CreatedAt")
            });
        }

        public static void SaveCustomer(Customer c)
        {
            c.Name = (c.Name ?? "").Trim();
            c.MachineCode = LicenseKey.NormalizeMachineCode(c.MachineCode);
            if (c.Name.Length == 0) throw new BusinessException("اكتب اسم العميل.");
            if (!MachinePattern.IsMatch(c.MachineCode))
                throw new BusinessException("رمز الجهاز غير صحيح. شكله مثل: 3F2A-91BC-0D44-7E10 (من شاشة الاشتراك عند العميل).");
            if (Db.ScalarInt(MachineExistsSql, Db.P("@machine", c.MachineCode), Db.P("@id", c.Id)) > 0)
                throw new BusinessException("رمز الجهاز هذا مسجل لعميل آخر.");

            SqlParameter[] p =
            {
                Db.P("@name", c.Name), Db.P("@phone", Clean(c.Phone)), Db.P("@location", Clean(c.Location)),
                Db.P("@machine", c.MachineCode), Db.P("@price", c.MonthlyPrice), Db.P("@notes", Clean(c.Notes)),
                Db.P("@active", c.IsActive), Db.P("@id", c.Id)
            };
            if (c.Id == 0) c.Id = Convert.ToInt32(Db.Scalar(InsertCustomerSql, p));
            else Db.Execute(UpdateCustomerSql, p);
        }

        /// <summary>
        /// يجدد الاشتراك: يبدأ من اليوم التالي لنهاية الاشتراك الحالي (إذا ما زال ساريًا)،
        /// أو من اليوم (إذا كان منتهيًا)، ويولّد مفتاح التجديد ويحفظ الدفعة.
        /// </summary>
        public static Renewal Renew(Customer c, int months, decimal amount, string notes)
        {
            if (months < 1 || months > 24) throw new BusinessException("عدد الأشهر من 1 إلى 24.");
            if (amount < 0) throw new BusinessException("المبلغ لا يمكن أن يكون سالبًا.");

            DateTime from = NextStartDate(c);
            DateTime to = from.AddMonths(months).AddDays(-1);
            string key = LicenseKey.Generate(SigningKeys.LoadPrivateKey(), c.MachineCode, to);

            var r = new Renewal
            {
                CustomerId = c.Id, Months = months, FromDate = from, ToDate = to,
                Amount = amount, LicenseKey = key, Notes = Clean(notes), CreatedAt = DateTime.Now
            };
            Db.Execute(InsertRenewalSql,
                Db.P("@customerId", r.CustomerId), Db.P("@months", r.Months), Db.P("@from", r.FromDate),
                Db.P("@to", r.ToDate), Db.P("@amount", r.Amount), Db.P("@key", r.LicenseKey), Db.P("@notes", r.Notes));
            c.ExpiryDate = to;
            return r;
        }

        public static DateTime NextStartDate(Customer c)
        {
            return c.ExpiryDate.HasValue && c.ExpiryDate.Value.Date >= DateTime.Today
                ? c.ExpiryDate.Value.Date.AddDays(1)
                : DateTime.Today;
        }

        public static List<Renewal> GetRenewals(int customerId)
        {
            return Db.Query(SelectRenewalsSql, r => new Renewal
            {
                Id = Db.GetInt(r, "Id"),
                CustomerId = Db.GetInt(r, "CustomerId"),
                Months = Db.GetInt(r, "Months"),
                FromDate = Db.GetDateTime(r, "FromDate"),
                ToDate = Db.GetDateTime(r, "ToDate"),
                Amount = Db.GetDecimal(r, "Amount"),
                LicenseKey = Db.GetString(r, "LicenseKey"),
                Notes = Db.GetString(r, "Notes"),
                CreatedAt = Db.GetDateTime(r, "CreatedAt")
            }, Db.P("@customerId", customerId));
        }

        public static decimal IncomeThisMonth()
        {
            return Db.ScalarDecimal(IncomeSinceSql, Db.P("@from", new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)));
        }

        /// <summary>رسالة جاهزة للعميل (واتساب) فيها المفتاح وطريقة التفعيل.</summary>
        public static string WhatsAppMessage(Customer c, Renewal r)
        {
            return "مرحبًا " + c.Name + "،\n" +
                   "تم تجديد اشتراك نظام المواقف (شركة نقرة) حتى " + r.ToDate.ToString("yyyy/MM/dd") + ".\n\n" +
                   "مفتاح التجديد:\n" + r.LicenseKey + "\n\n" +
                   "طريقة التفعيل: افتح البرنامج ← الإعدادات ← الاشتراك ← تجديد الاشتراك ← لصق المفتاح ← تفعيل.\n" +
                   "شكرًا لثقتكم.";
        }

        private static string Clean(string s)
        {
            return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        }
    }

    /// <summary>
    /// مفاتيح التوقيع:
    ///   الخاص: في جهاز البائع فقط (%AppData%\NaqraLicenseManager\private.key) - لا يُشارك أبدًا.
    ///   العام: يُضمَّن في برنامج العملاء (src/ParkingSystem.Core/license-public.key).
    /// </summary>
    public static class SigningKeys
    {
        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NaqraLicenseManager"); }
        }

        public static string PrivateKeyPath { get { return Path.Combine(Folder, "private.key"); } }

        public static bool Exists { get { return File.Exists(PrivateKeyPath); } }

        public static string LoadPrivateKey()
        {
            if (!Exists) throw new BusinessException("لم تُنشأ مفاتيح التوقيع بعد. افتح \"مفاتيح التوقيع\" أولًا.");
            return File.ReadAllText(PrivateKeyPath).Trim();
        }

        public static string PublicKey { get { return LicenseKey.PublicKeyFromPrivate(LoadPrivateKey()); } }

        public static void Create()
        {
            if (Exists) throw new BusinessException("المفاتيح موجودة بالفعل. إنشاء مفاتيح جديدة يُبطل كل مفاتيح العملاء الحالية.");
            string privateKey, publicKey;
            LicenseKey.CreateKeyPair(out privateKey, out publicKey);
            Directory.CreateDirectory(Folder);
            File.WriteAllText(PrivateKeyPath, privateKey);
        }

        /// <summary>يستورد مفتاحًا خاصًا من نسخة احتياطية (عند نقل البرنامج لجهاز جديد).</summary>
        public static void Import(string file)
        {
            string key = File.ReadAllText(file).Trim();
            LicenseKey.PublicKeyFromPrivate(key); // يتأكد أن الملف مفتاح صحيح
            Directory.CreateDirectory(Folder);
            File.WriteAllText(PrivateKeyPath, key);
        }

        /// <summary>يكتب المفتاح العام داخل مشروع برنامج العملاء ليُضمَّن عند البناء.</summary>
        public static string WritePublicKeyToProject(string solutionFolder)
        {
            if (!File.Exists(Path.Combine(solutionFolder, "ParkingSystem.sln")))
                throw new BusinessException("هذا ليس مجلد المشروع. اختر المجلد الذي فيه ParkingSystem.sln");
            string path = Path.Combine(solutionFolder, "src", "ParkingSystem.Core", "license-public.key");
            File.WriteAllText(path, PublicKey);
            return path;
        }
    }
}
