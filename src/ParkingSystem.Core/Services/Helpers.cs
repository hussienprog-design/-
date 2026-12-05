using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ParkingSystem.Core.Models;

namespace ParkingSystem.Core.Services
{
    /// <summary>توحيد كتابة رقم اللوحة حتى لا تُسجَّل نفس اللوحة بصيغتين مختلفتين.</summary>
    public static class PlateHelper
    {
        /// <summary>
        /// يكتب اللوحة دائمًا بنفس الشكل مهما كانت طريقة الكتابة:
        ///   - الأرقام العربية (١٢٣) تتحول إلى (123)
        ///   - الحروف الإنجليزية تصبح كبيرة
        ///   - مسافة واحدة بين مجموعة الأرقام ومجموعة الحروف
        ///   - الحروف العربية تُفصل بمسافات (مثل اللوحات السعودية)
        /// أمثلة: "123abc" و "123 ABC" ← "123 ABC"
        ///        "١٢٣٤أبج" و "1234  أ ب ج" ← "1234 أ ب ج"
        /// </summary>
        public static string Normalize(string plate)
        {
            if (plate == null) return "";

            // 1) نحذف كل المسافات ونوحّد الأرقام والحروف
            var chars = new StringBuilder();
            foreach (char c in plate)
            {
                char ch = c;
                if (ch >= '\u0660' && ch <= '\u0669') ch = (char)('0' + (ch - '\u0660'));   // أرقام عربية
                if (ch >= '\u06F0' && ch <= '\u06F9') ch = (char)('0' + (ch - '\u06F0'));   // أرقام فارسية
                if (char.IsWhiteSpace(ch) || ch == '-' || ch == '\u0640') continue;          // مسافات وشرطات وتطويل
                chars.Append(char.ToUpperInvariant(ch));
            }

            // 2) نقسمها إلى مجموعات: أرقام / حروف، ونضع مسافة بين كل مجموعة
            var result = new StringBuilder();
            for (int i = 0; i < chars.Length; i++)
            {
                char ch = chars[i];
                if (i > 0)
                {
                    char prev = chars[i - 1];
                    bool groupChanged = char.IsDigit(prev) != char.IsDigit(ch);
                    bool arabicLetters = IsArabicLetter(prev) && IsArabicLetter(ch);
                    if (groupChanged || arabicLetters) result.Append(' ');
                }
                result.Append(ch);
            }
            return result.ToString();
        }

        private static bool IsArabicLetter(char c)
        {
            return c >= '\u0621' && c <= '\u064A';
        }

        public static bool IsValid(string normalizedPlate)
        {
            return !string.IsNullOrWhiteSpace(normalizedPlate) && normalizedPlate.Length >= 2 && normalizedPlate.Length <= 20;
        }
    }

    /// <summary>
    /// رمز QR للفاتورة الضريبية المبسطة حسب متطلبات هيئة الزكاة والضريبة والجمارك (المرحلة الأولى).
    /// يتكون من 5 حقول بصيغة TLV (رقم الحقل + الطول + القيمة) ثم يُحوَّل إلى Base64:
    ///   1 اسم البائع، 2 الرقم الضريبي، 3 وقت الفاتورة، 4 الإجمالي شامل الضريبة، 5 مبلغ الضريبة.
    /// </summary>
    public static class ZatcaQr
    {
        public static string Build(string sellerName, string vatNumber, DateTime invoiceTime, decimal total, decimal vat)
        {
            var bytes = new List<byte>();
            AddField(bytes, 1, sellerName ?? "");
            AddField(bytes, 2, vatNumber ?? "");
            AddField(bytes, 3, invoiceTime.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            AddField(bytes, 4, total.ToString("0.00", CultureInfo.InvariantCulture));
            AddField(bytes, 5, vat.ToString("0.00", CultureInfo.InvariantCulture));
            return Convert.ToBase64String(bytes.ToArray());
        }

        private static void AddField(List<byte> bytes, byte tag, string value)
        {
            byte[] valueBytes = Encoding.UTF8.GetBytes(value);
            if (valueBytes.Length > 255)
                throw new ArgumentException("قيمة الحقل " + tag + " أطول من المسموح (255 بايت).");
            bytes.Add(tag);
            bytes.Add((byte)valueBytes.Length);
            bytes.AddRange(valueBytes);
        }
    }

    /// <summary>بيانات الجلسة الحالية: المستخدم الذي سجّل الدخول، ورديته، والإعدادات.</summary>
    public static class Session
    {
        public static User CurrentUser { get; set; }
        public static Shift CurrentShift { get; set; }
        public static AppSettings Settings { get; set; }
        public static LicenseStatus License { get; set; }
        public static string MachineCode { get; set; }

        public static bool IsAdmin { get { return CurrentUser != null && CurrentUser.IsAdmin; } }

        public static int? ShiftId { get { return CurrentShift == null ? (int?)null : CurrentShift.Id; } }

        public static void Clear()
        {
            CurrentUser = null;
            CurrentShift = null;
        }
    }

    /// <summary>تنسيق المبالغ والتواريخ بشكل موحد في كل الشاشات والإيصالات.</summary>
    public static class Fmt
    {
        /// <summary>رمز العملة المستخدم في كل الشاشات والإيصالات (ريال يمني).</summary>
        public const string Currency = "ر.ي";

        public static string Money(decimal value)
        {
            return value.ToString("#,##0.00", CultureInfo.InvariantCulture) + " " + Currency;
        }

        public static string Number(decimal value)
        {
            return value.ToString("#,##0.00", CultureInfo.InvariantCulture);
        }

        public static string Time(DateTime value)
        {
            return value.ToString("hh:mm tt", CultureInfo.InvariantCulture).Replace("AM", "ص").Replace("PM", "م");
        }

        public static string Date(DateTime value)
        {
            return value.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
        }

        public static string DateTimeText(DateTime value)
        {
            return Date(value) + " " + Time(value);
        }
    }

    /// <summary>تصدير البيانات إلى ملف CSV يفتح في Excel (مع دعم العربي).</summary>
    public static class CsvExporter
    {
        public static void Export(string path, string[] headers, IEnumerable<string[]> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", Array.ConvertAll(headers, Escape)));
            foreach (string[] row in rows)
            {
                sb.AppendLine(string.Join(",", Array.ConvertAll(row, Escape)));
            }
            // UTF-8 مع BOM حتى يعرض Excel الحروف العربية بشكل صحيح
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        public static string Escape(string value)
        {
            if (value == null) return "";
            if (value.Contains(",") || value.Contains("\"") || value.Contains("\n") || value.Contains("\r"))
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }
    }
}
