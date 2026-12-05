using System;
using System.Security.Cryptography;
using System.Text;

namespace ParkingSystem.Core.Services
{
    /// <summary>
    /// تشفير كلمات المرور باستخدام PBKDF2 (معيار آمن ومعتمد).
    /// كلمة المرور نفسها لا تُحفظ أبدًا في قاعدة البيانات، بل "بصمتها" فقط.
    /// الصيغة المحفوظة: PBKDF2$عدد_التكرارات$الملح$البصمة
    /// </summary>
    public static class PasswordHasher
    {
        private const int Iterations = 100000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        public static string Hash(string password)
        {
            if (password == null) throw new ArgumentNullException("password");

            byte[] salt = new byte[SaltSize];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            byte[] hash = Derive(password, salt, Iterations);
            return "PBKDF2$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        }

        public static bool Verify(string password, string stored)
        {
            if (password == null || string.IsNullOrEmpty(stored)) return false;

            string[] parts = stored.Split('$');
            if (parts.Length != 4 || parts[0] != "PBKDF2") return false;

            int iterations;
            if (!int.TryParse(parts[1], out iterations)) return false;

            byte[] salt, expected;
            try
            {
                salt = Convert.FromBase64String(parts[2]);
                expected = Convert.FromBase64String(parts[3]);
            }
            catch (FormatException)
            {
                return false;
            }

            byte[] actual = Derive(password, salt, iterations);
            return SlowEquals(actual, expected);
        }

        private static byte[] Derive(string password, byte[] salt, int iterations)
        {
#if NET6_0_OR_GREATER
            return Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashSize);
#else
            using (var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
            {
                return pbkdf2.GetBytes(HashSize);
            }
#endif
        }

        /// <summary>مقارنة بزمن ثابت حتى لا يمكن تخمين البصمة من سرعة المقارنة.</summary>
        private static bool SlowEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }

    /// <summary>
    /// نظام الترخيص (لحماية النظام عند بيعه).
    ///
    /// الفكرة:
    ///   - كل جهاز له "رمز جهاز" ثابت يظهر للعميل في شاشة التفعيل.
    ///   - العميل يرسل لك رمز الجهاز، وأنت تولّد له مفتاحًا ببرنامج LicenseGenerator.
    ///   - المفتاح = تاريخ الانتهاء + توقيع (HMAC) لا يمكن تزويره بدون "المفتاح السري".
    ///
    /// شكل المفتاح: 20271231-ABCD-EF01-2345-6789   (00000000 = ترخيص دائم)
    ///
    /// مهم: غيّر SecretKey قبل بيع النظام، واحتفظ به عندك فقط.
    /// </summary>
    public static class LicenseKey
    {
        private const string SecretKey = "CHANGE-ME-Parking-System-Secret-2026";
        public const string Lifetime = "00000000";
        public const int TrialDays = 30; // شهر

        /// <summary>يولّد مفتاح ترخيص لجهاز معين حتى تاريخ معين (null = دائم).</summary>
        public static string Generate(string machineCode, DateTime? expiry)
        {
            string expiryText = expiry.HasValue ? expiry.Value.ToString("yyyyMMdd") : Lifetime;
            string signature = Sign(NormalizeMachineCode(machineCode) + "|" + expiryText);
            return expiryText + "-" + signature.Substring(0, 4) + "-" + signature.Substring(4, 4) + "-" +
                   signature.Substring(8, 4) + "-" + signature.Substring(12, 4);
        }

        /// <summary>يتحقق من المفتاح. يرجع true مع تاريخ الانتهاء (null = دائم) إذا كان صحيحًا لهذا الجهاز.</summary>
        public static bool Validate(string key, string machineCode, out DateTime? expiry)
        {
            expiry = null;
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(machineCode)) return false;

            string cleanKey = key.Trim().ToUpperInvariant();
            if (cleanKey.Length < 9 || cleanKey[8] != '-') return false;

            string expiryText = cleanKey.Substring(0, 8);
            string expected = Generate(machineCode, ParseExpiry(expiryText));
            if (expected != cleanKey) return false;

            expiry = ParseExpiry(expiryText);
            return true;
        }

        private static DateTime? ParseExpiry(string text)
        {
            if (text == Lifetime) return null;
            DateTime date;
            if (DateTime.TryParseExact(text, "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
                                       System.Globalization.DateTimeStyles.None, out date))
                return date;
            // تاريخ غير صالح: نرجع تاريخًا قديمًا فيفشل التحقق
            return new DateTime(2000, 1, 1);
        }

        /// <summary>يحوّل معلومات الجهاز إلى رمز قصير مقروء مثل: 3F2A-91BC-0D44-7E10</summary>
        public static string MachineCodeFrom(string rawMachineInfo)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(rawMachineInfo ?? ""));
                string hex = ToHex(bytes).Substring(0, 16);
                return hex.Substring(0, 4) + "-" + hex.Substring(4, 4) + "-" + hex.Substring(8, 4) + "-" + hex.Substring(12, 4);
            }
        }

        public static string NormalizeMachineCode(string code)
        {
            return (code ?? "").Trim().ToUpperInvariant();
        }

        private static string Sign(string data)
        {
            using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(SecretKey)))
            {
                return ToHex(hmac.ComputeHash(Encoding.UTF8.GetBytes(data)));
            }
        }

        private static string ToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("X2"));
            return sb.ToString();
        }
    }

    /// <summary>حالة الترخيص الحالية للبرنامج.</summary>
    public class LicenseStatus
    {
        public bool IsLicensed { get; set; }
        public DateTime? Expiry { get; set; }      // null مع IsLicensed = دائم
        public bool IsTrial { get; set; }
        public int TrialDaysLeft { get; set; }

        /// <summary>هل يُسمح باستخدام البرنامج الآن؟</summary>
        public bool CanUse { get { return IsLicensed || (IsTrial && TrialDaysLeft > 0); } }

        public string Description
        {
            get
            {
                if (IsLicensed)
                    return Expiry.HasValue ? "مفعّل حتى " + Expiry.Value.ToString("yyyy/MM/dd") : "مفعّل - ترخيص دائم";
                if (IsTrial && TrialDaysLeft > 0)
                    return "نسخة تجريبية - متبقٍ " + TrialDaysLeft + " يوم";
                return "انتهت الفترة التجريبية أو الترخيص";
            }
        }

        /// <summary>يحسب حالة الترخيص من المفتاح المحفوظ وتاريخ التثبيت.</summary>
        public static LicenseStatus Evaluate(string licenseKey, string machineCode, string installDate, DateTime today)
        {
            var status = new LicenseStatus();

            DateTime? expiry;
            if (LicenseKey.Validate(licenseKey, machineCode, out expiry) &&
                (!expiry.HasValue || expiry.Value.Date >= today.Date))
            {
                status.IsLicensed = true;
                status.Expiry = expiry;
                return status;
            }

            DateTime installed;
            if (!DateTime.TryParseExact(installDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                        System.Globalization.DateTimeStyles.None, out installed))
            {
                installed = today;
            }

            int used = (int)(today.Date - installed.Date).TotalDays;
            status.IsTrial = true;
            status.TrialDaysLeft = Math.Max(0, Math.Min(LicenseKey.TrialDays, LicenseKey.TrialDays - used));
            return status;
        }
    }
}
