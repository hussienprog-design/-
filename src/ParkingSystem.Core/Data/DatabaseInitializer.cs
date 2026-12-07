using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using ParkingSystem.Core.Models;
using ParkingSystem.Core.Services;

namespace ParkingSystem.Core.Data
{
    /// <summary>
    /// يجهّز قاعدة البيانات عند تشغيل البرنامج:
    ///   1) ينشئ قاعدة البيانات إن لم تكن موجودة.
    ///   2) ينفذ سكربت الجداول (database/ParkingDB.sql) - آمن للتكرار.
    ///   3) يضيف الإعدادات الافتراضية والمستخدم المدير الأول.
    /// بهذا يعمل البرنامج من أول مرة بدون أي خطوات يدوية.
    /// </summary>
    public static class DatabaseInitializer
    {
        public const string DefaultAdminUsername = "admin";
        public const string DefaultAdminPassword = "admin123";

        public static void Initialize()
        {
            CreateDatabaseIfMissing();
            RunSchemaScript();
            SeedData();
        }

        private static void CreateDatabaseIfMissing()
        {
            var builder = new SqlConnectionStringBuilder(Db.ConnectionString);
            string dbName = builder.InitialCatalog;

            if (string.IsNullOrWhiteSpace(dbName))
                throw new InvalidOperationException("نص الاتصال يجب أن يحتوي على اسم قاعدة البيانات (Database=...).");
            if (!Regex.IsMatch(dbName, "^[A-Za-z0-9_]+$"))
                throw new InvalidOperationException("اسم قاعدة البيانات يجب أن يحتوي على حروف إنجليزية وأرقام فقط.");

            builder.InitialCatalog = "master";
            using (var connection = new SqlConnection(builder.ConnectionString))
            {
                connection.Open();
                string sql = "IF DB_ID(@name) IS NULL CREATE DATABASE [" + dbName + "]";
                using (var command = Db.CreateCommand(connection, null, sql, new[] { Db.P("@name", dbName) }))
                {
                    command.CommandTimeout = 120;
                    command.ExecuteNonQuery();
                }
            }
        }

        private static void RunSchemaScript()
        {
            using (var connection = Db.OpenConnection())
            {
                foreach (string batch in SplitBatches(ReadEmbeddedScript()))
                {
                    using (var command = Db.CreateCommand(connection, null, batch, null))
                    {
                        command.ExecuteNonQuery();
                    }
                }
            }
        }

        private static void SeedData()
        {
            var settingsRepo = new SettingsRepository();
            settingsRepo.InsertMissingDefaults();

            // تاريخ التثبيت يُستخدم لحساب الفترة التجريبية
            AppSettings settings = settingsRepo.Load();

            // الاسم الافتراضي القديم يتحول إلى الاسم الجديد (لا يغيّر اسمًا كتبه العميل بنفسه)
            if (settings.BusinessName == "مواقف السيارات" || settings.BusinessName == "عدن باركنج")
                settingsRepo.SaveValue("BusinessName", new AppSettings().BusinessName);

            if (string.IsNullOrWhiteSpace(settings.InstallDate))
            {
                settingsRepo.SaveValue("InstallDate", DateTime.Today.ToString("yyyy-MM-dd"));
            }

            // أول مستخدم: مدير، ويُطلب منه تغيير كلمة المرور عند أول دخول
            var users = new UserRepository();
            if (users.Count() == 0)
            {
                users.Add(new User
                {
                    Username = DefaultAdminUsername,
                    FullName = "مدير النظام",
                    PasswordHash = PasswordHasher.Hash(DefaultAdminPassword),
                    Role = Roles.Admin,
                    IsActive = true,
                    MustChangePassword = true
                });
            }
        }

        /// <summary>يقرأ السكربت المضمّن داخل البرنامج.</summary>
        public static string ReadEmbeddedScript()
        {
            Assembly assembly = typeof(DatabaseInitializer).Assembly;
            using (Stream stream = assembly.GetManifestResourceStream("ParkingDB.sql"))
            {
                if (stream == null) throw new InvalidOperationException("لم يتم العثور على سكربت قاعدة البيانات داخل البرنامج.");
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        /// <summary>
        /// يقسم السكربت عند كل سطر يحتوي على GO فقط
        /// (GO ليست أمر SQL، بل فاصل يفهمه SSMS فقط، لذلك نقسم يدويًا).
        /// </summary>
        public static List<string> SplitBatches(string script)
        {
            var batches = new List<string>();
            var current = new StringBuilder();
            string[] lines = script.Replace("\r\n", "\n").Split('\n');

            foreach (string line in lines)
            {
                if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
                {
                    AddBatch(batches, current);
                }
                else
                {
                    current.AppendLine(line);
                }
            }
            AddBatch(batches, current);
            return batches;
        }

        private static void AddBatch(List<string> batches, StringBuilder current)
        {
            string text = current.ToString();
            current.Clear();
            if (!string.IsNullOrWhiteSpace(RemoveComments(text))) batches.Add(text);
        }

        private static string RemoveComments(string sql)
        {
            string noBlock = Regex.Replace(sql, @"/\*.*?\*/", "", RegexOptions.Singleline);
            return Regex.Replace(noBlock, @"--[^\n]*", "");
        }
    }
}
