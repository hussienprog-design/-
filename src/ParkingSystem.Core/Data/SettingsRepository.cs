using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.SqlClient;
using ParkingSystem.Core.Models;

namespace ParkingSystem.Core.Data
{
    /// <summary>
    /// قراءة وحفظ الإعدادات في جدول Settings.
    /// كل خاصية في AppSettings تقابل صفًا في الجدول بنفس الاسم.
    /// </summary>
    public class SettingsRepository
    {
        public const string SelectAllSql = "SELECT SettingKey, SettingValue FROM dbo.Settings";

        public const string UpsertSql =
            @"UPDATE dbo.Settings SET SettingValue = @value WHERE SettingKey = @key;
              IF @@ROWCOUNT = 0
                  INSERT INTO dbo.Settings (SettingKey, SettingValue) VALUES (@key, @value);";

        public const string InsertIfMissingSql =
            @"IF NOT EXISTS (SELECT 1 FROM dbo.Settings WHERE SettingKey = @key)
                  INSERT INTO dbo.Settings (SettingKey, SettingValue) VALUES (@key, @value)";

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>يقرأ كل الإعدادات. أي إعداد غير موجود يأخذ القيمة الافتراضية.</summary>
        public AppSettings Load()
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in Db.Query(SelectAllSql, r => new KeyValuePair<string, string>(
                         Db.GetString(r, "SettingKey"), Db.GetString(r, "SettingValue"))))
            {
                values[pair.Key] = pair.Value;
            }
            return FromDictionary(values);
        }

        /// <summary>يحفظ كل الإعدادات.</summary>
        public void Save(AppSettings settings)
        {
            foreach (var pair in ToDictionary(settings))
            {
                Db.Execute(UpsertSql, Db.P("@key", pair.Key), Db.P("@value", pair.Value));
            }
        }

        /// <summary>يحفظ إعدادًا واحدًا فقط (مثل مفتاح الترخيص).</summary>
        public void SaveValue(string key, string value)
        {
            Db.Execute(UpsertSql, Db.P("@key", key), Db.P("@value", value));
        }

        /// <summary>يضيف الإعدادات الافتراضية الناقصة فقط، ولا يغيّر الموجودة (يُستدعى عند أول تشغيل).</summary>
        public void InsertMissingDefaults()
        {
            foreach (var pair in ToDictionary(new AppSettings()))
            {
                Db.Execute(InsertIfMissingSql, Db.P("@key", pair.Key), Db.P("@value", pair.Value));
            }
        }

        // ------------------------------------------------------------------
        // التحويل بين الكائن والقاموس (مكتوب يدويًا ليكون واضحًا لكل من يقرأ الكود)
        // ------------------------------------------------------------------

        public static Dictionary<string, string> ToDictionary(AppSettings s)
        {
            return new Dictionary<string, string>
            {
                { "BusinessName", s.BusinessName },
                { "BusinessPhone", s.BusinessPhone },
                { "BusinessAddress", s.BusinessAddress },
                { "VatNumber", s.VatNumber },
                { "LogoPath", s.LogoPath },
                { "GateName", s.GateName },

                { "Capacity", s.Capacity.ToString(Inv) },
                { "FirstHourPrice", s.FirstHourPrice.ToString(Inv) },
                { "ExtraHourPrice", s.ExtraHourPrice.ToString(Inv) },
                { "DailyMax", s.DailyMax.ToString(Inv) },
                { "GraceMinutes", s.GraceMinutes.ToString(Inv) },
                { "LostTicketFee", s.LostTicketFee.ToString(Inv) },
                { "SubscriptionMonthlyPrice", s.SubscriptionMonthlyPrice.ToString(Inv) },
                { "RentalMonthlyPrice", s.RentalMonthlyPrice.ToString(Inv) },

                { "VatEnabled", s.VatEnabled ? "1" : "0" },
                { "VatRate", s.VatRate.ToString(Inv) },
                { "PricesIncludeVat", s.PricesIncludeVat ? "1" : "0" },

                { "PrinterName", s.PrinterName },
                { "PaperWidthMm", s.PaperWidthMm.ToString(Inv) },
                { "AutoPrintEntry", s.AutoPrintEntry ? "1" : "0" },
                { "AutoPrintExit", s.AutoPrintExit ? "1" : "0" },
                { "PrintLogo", s.PrintLogo ? "1" : "0" },
                { "PrintZatcaQr", s.PrintZatcaQr ? "1" : "0" },
                { "PrintPreview", s.PrintPreview ? "1" : "0" },
                { "ReceiptFooter", s.ReceiptFooter },

                { "LicenseKey", s.LicenseKey },
                { "LicenseCustomer", s.LicenseCustomer },
                { "InstallDate", s.InstallDate },
                { "LastRunDate", s.LastRunDate },
                { "BackupFolder", s.BackupFolder }
            };
        }

        public static AppSettings FromDictionary(Dictionary<string, string> v)
        {
            var d = new AppSettings(); // القيم الافتراضية
            return new AppSettings
            {
                BusinessName = Str(v, "BusinessName", d.BusinessName),
                BusinessPhone = Str(v, "BusinessPhone", d.BusinessPhone),
                BusinessAddress = Str(v, "BusinessAddress", d.BusinessAddress),
                VatNumber = Str(v, "VatNumber", d.VatNumber),
                LogoPath = Str(v, "LogoPath", d.LogoPath),
                GateName = Str(v, "GateName", d.GateName),

                Capacity = Int(v, "Capacity", d.Capacity),
                FirstHourPrice = Dec(v, "FirstHourPrice", d.FirstHourPrice),
                ExtraHourPrice = Dec(v, "ExtraHourPrice", d.ExtraHourPrice),
                DailyMax = Dec(v, "DailyMax", d.DailyMax),
                GraceMinutes = Int(v, "GraceMinutes", d.GraceMinutes),
                LostTicketFee = Dec(v, "LostTicketFee", d.LostTicketFee),
                SubscriptionMonthlyPrice = Dec(v, "SubscriptionMonthlyPrice", d.SubscriptionMonthlyPrice),
                RentalMonthlyPrice = Dec(v, "RentalMonthlyPrice", d.RentalMonthlyPrice),

                VatEnabled = Bool(v, "VatEnabled", d.VatEnabled),
                VatRate = Dec(v, "VatRate", d.VatRate),
                PricesIncludeVat = Bool(v, "PricesIncludeVat", d.PricesIncludeVat),

                PrinterName = Str(v, "PrinterName", d.PrinterName),
                PaperWidthMm = Int(v, "PaperWidthMm", d.PaperWidthMm),
                AutoPrintEntry = Bool(v, "AutoPrintEntry", d.AutoPrintEntry),
                AutoPrintExit = Bool(v, "AutoPrintExit", d.AutoPrintExit),
                PrintLogo = Bool(v, "PrintLogo", d.PrintLogo),
                PrintZatcaQr = Bool(v, "PrintZatcaQr", d.PrintZatcaQr),
                PrintPreview = Bool(v, "PrintPreview", d.PrintPreview),
                ReceiptFooter = Str(v, "ReceiptFooter", d.ReceiptFooter),

                LicenseKey = Str(v, "LicenseKey", d.LicenseKey),
                LicenseCustomer = Str(v, "LicenseCustomer", d.LicenseCustomer),
                InstallDate = Str(v, "InstallDate", d.InstallDate),
                LastRunDate = Str(v, "LastRunDate", d.LastRunDate),
                BackupFolder = Str(v, "BackupFolder", d.BackupFolder)
            };
        }

        private static string Str(Dictionary<string, string> v, string key, string fallback)
        {
            string value;
            return v.TryGetValue(key, out value) && value != null ? value : fallback;
        }

        private static int Int(Dictionary<string, string> v, string key, int fallback)
        {
            string value;
            int result;
            if (v.TryGetValue(key, out value) && int.TryParse(value, NumberStyles.Integer, Inv, out result))
                return result;
            return fallback;
        }

        private static decimal Dec(Dictionary<string, string> v, string key, decimal fallback)
        {
            string value;
            decimal result;
            if (v.TryGetValue(key, out value) && decimal.TryParse(value, NumberStyles.Number, Inv, out result))
                return result;
            return fallback;
        }

        private static bool Bool(Dictionary<string, string> v, string key, bool fallback)
        {
            string value;
            if (v.TryGetValue(key, out value) && value != null)
                return value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
            return fallback;
        }
    }
}
