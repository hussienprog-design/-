using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace ParkingSystem.Core.Services
{
    /// <summary>
    /// نظام الاشتراك (الترخيص) للعملاء الذين يشترون النظام. يعمل بدون إنترنت.
    ///
    /// الفكرة باختصار:
    ///   1) كل جهاز له "رمز جهاز" ثابت (مثل 3F2A-91BC-0D44-7E10) يظهر للعميل في شاشة التفعيل.
    ///   2) البائع يجدد اشتراك العميل من برنامج "إدارة الاشتراكات" فيولّد له "مفتاح تجديد".
    ///   3) المفتاح = تاريخ نهاية الاشتراك + توقيع رقمي (ECDSA) لرمز الجهاز والتاريخ.
    ///   4) برنامج العميل يتحقق من التوقيع بـ"المفتاح العام" المضمّن فيه.
    ///
    /// لماذا التوقيع الرقمي؟
    ///   التوقيع يحتاج "المفتاح الخاص" الموجود فقط عند البائع. برنامج العميل فيه "المفتاح العام" فقط،
    ///   وهو يتحقق ولا يستطيع التوليد. فحتى لو فك أحد كود البرنامج، لا يستطيع صنع مفاتيح تجديد.
    ///
    /// شكل المفتاح: 20270105-XXXXXXXX-XXXXXXXX-... (التاريخ ثم التوقيع)
    /// يُنسخ ويُلصق (مثلًا عبر واتساب)، ولا يحتاج العميل كتابته يدويًا.
    /// </summary>
    public static class LicenseKey
    {
        public const int TrialDays = 30;        // الفترة التجريبية: شهر
        public const int WarningDays = 7;       // التنبيه قبل انتهاء الاشتراك بأسبوع

        private const string SignedPrefix = "NAQRA-PARKING|v1|";
        private const string PublicKeyResource = "license-public.key";
        private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        private static string embeddedPublicKey;
        private static bool embeddedLoaded;

        /// <summary>
        /// المفتاح العام المضمّن في البرنامج (من ملف license-public.key في مشروع Core).
        /// null = لم يُجهَّز بعد (ينشئه برنامج إدارة الاشتراكات أول مرة).
        /// </summary>
        public static string EmbeddedPublicKey
        {
            get
            {
                if (!embeddedLoaded)
                {
                    embeddedLoaded = true;
                    using (Stream stream = typeof(LicenseKey).Assembly.GetManifestResourceStream(PublicKeyResource))
                    {
                        if (stream != null)
                        {
                            using (var reader = new StreamReader(stream, Encoding.UTF8))
                            {
                                string text = reader.ReadToEnd().Trim();
                                embeddedPublicKey = text.Length > 0 ? text : null;
                            }
                        }
                    }
                }
                return embeddedPublicKey;
            }
        }

        public static bool HasEmbeddedPublicKey { get { return EmbeddedPublicKey != null; } }

        // ------------------------------------------------------------------
        // عند البائع: إنشاء المفاتيح وتوقيع التجديد
        // ------------------------------------------------------------------

        /// <summary>ينشئ زوج مفاتيح جديد (مرة واحدة فقط عند البائع).</summary>
        public static void CreateKeyPair(out string privateKey, out string publicKey)
        {
            using (ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256))
            {
                privateKey = Convert.ToBase64String(ecdsa.ExportPkcs8PrivateKey());
                publicKey = Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo());
            }
        }

        /// <summary>يستخرج المفتاح العام من المفتاح الخاص.</summary>
        public static string PublicKeyFromPrivate(string privateKey)
        {
            using (ECDsa ecdsa = ECDsa.Create())
            {
                int read;
                ecdsa.ImportPkcs8PrivateKey(Convert.FromBase64String(privateKey), out read);
                return Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo());
            }
        }

        /// <summary>يولّد مفتاح تجديد لجهاز معين حتى تاريخ معين (يحتاج المفتاح الخاص للبائع).</summary>
        public static string Generate(string privateKey, string machineCode, DateTime expiry)
        {
            string expiryText = expiry.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            byte[] data = Encoding.UTF8.GetBytes(SignedPrefix + NormalizeMachineCode(machineCode) + "|" + expiryText);

            using (ECDsa ecdsa = ECDsa.Create())
            {
                int read;
                ecdsa.ImportPkcs8PrivateKey(Convert.FromBase64String(privateKey), out read);
                byte[] signature = ecdsa.SignData(data, HashAlgorithmName.SHA256);
                return expiryText + "-" + Group(ToBase32(signature), 8);
            }
        }

        // ------------------------------------------------------------------
        // عند العميل: التحقق
        // ------------------------------------------------------------------

        /// <summary>يتحقق من المفتاح بالمفتاح العام المضمّن في البرنامج.</summary>
        public static bool Validate(string key, string machineCode, out DateTime expiry)
        {
            return Validate(EmbeddedPublicKey, key, machineCode, out expiry);
        }

        /// <summary>يتحقق أن المفتاح صادر من البائع لهذا الجهاز، ويرجع تاريخ نهاية الاشتراك.</summary>
        public static bool Validate(string publicKey, string key, string machineCode, out DateTime expiry)
        {
            expiry = DateTime.MinValue;
            if (string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(machineCode))
                return false;

            // نتجاهل المسافات والأسطر الجديدة التي قد تضاف عند النسخ من واتساب
            var clean = new StringBuilder();
            foreach (char c in key.ToUpperInvariant())
                if (!char.IsWhiteSpace(c)) clean.Append(c);
            string text = clean.ToString();

            int dash = text.IndexOf('-');
            if (dash != 8) return false;

            string expiryText = text.Substring(0, 8);
            DateTime date;
            if (!DateTime.TryParseExact(expiryText, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
                return false;

            byte[] signature = FromBase32(text.Substring(9).Replace("-", ""));
            if (signature == null || signature.Length != 64) return false;

            byte[] data = Encoding.UTF8.GetBytes(SignedPrefix + NormalizeMachineCode(machineCode) + "|" + expiryText);
            try
            {
                using (ECDsa ecdsa = ECDsa.Create())
                {
                    int read;
                    ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out read);
                    if (!ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256)) return false;
                }
            }
            catch (CryptographicException)
            {
                return false;
            }
            catch (FormatException)
            {
                return false;
            }

            expiry = date;
            return true;
        }

        /// <summary>يحوّل معلومات الجهاز إلى رمز قصير مقروء مثل: 3F2A-91BC-0D44-7E10</summary>
        public static string MachineCodeFrom(string rawMachineInfo)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(rawMachineInfo ?? ""));
                var hex = new StringBuilder();
                for (int i = 0; i < 8; i++) hex.Append(bytes[i].ToString("X2"));
                string h = hex.ToString();
                return h.Substring(0, 4) + "-" + h.Substring(4, 4) + "-" + h.Substring(8, 4) + "-" + h.Substring(12, 4);
            }
        }

        /// <summary>
        /// يوحّد كتابة رمز الجهاز: يحوّل الأرقام العربية (٣) إلى (3)، ويحذف المسافات،
        /// ويضيف الشرطات إذا كُتب الرمز بدونها (3F2A91BC0D447E10 ← 3F2A-91BC-0D44-7E10).
        /// </summary>
        public static string NormalizeMachineCode(string code)
        {
            var sb = new StringBuilder();
            foreach (char c in code ?? "")
            {
                char ch = c;
                if (ch >= '\u0660' && ch <= '\u0669') ch = (char)('0' + (ch - '\u0660'));
                if (ch >= '\u06F0' && ch <= '\u06F9') ch = (char)('0' + (ch - '\u06F0'));
                if (char.IsWhiteSpace(ch) || ch == '-' || ch == '\u200F' || ch == '\u200E') continue;
                sb.Append(char.ToUpperInvariant(ch));
            }
            string text = sb.ToString();
            if (text.Length != 16) return text;
            return text.Substring(0, 4) + "-" + text.Substring(4, 4) + "-" + text.Substring(8, 4) + "-" + text.Substring(12, 4);
        }

        // ------------------------------------------------------------------
        // Base32: حروف كبيرة وأرقام فقط (لا تلتبس عند النسخ)
        // ------------------------------------------------------------------

        private static string ToBase32(byte[] data)
        {
            var sb = new StringBuilder();
            int buffer = 0, bits = 0;
            foreach (byte b in data)
            {
                buffer = (buffer << 8) | b;
                bits += 8;
                while (bits >= 5)
                {
                    sb.Append(Base32Alphabet[(buffer >> (bits - 5)) & 31]);
                    bits -= 5;
                }
            }
            if (bits > 0) sb.Append(Base32Alphabet[(buffer << (5 - bits)) & 31]);
            return sb.ToString();
        }

        private static byte[] FromBase32(string text)
        {
            var bytes = new System.Collections.Generic.List<byte>();
            int buffer = 0, bits = 0;
            foreach (char c in text)
            {
                int value = Base32Alphabet.IndexOf(c);
                if (value < 0) return null;
                buffer = (buffer << 5) | value;
                bits += 5;
                if (bits >= 8)
                {
                    bytes.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                    bits -= 8;
                }
            }
            return bytes.ToArray();
        }

        private static string Group(string text, int size)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < text.Length; i += size)
            {
                if (sb.Length > 0) sb.Append('-');
                sb.Append(text.Substring(i, Math.Min(size, text.Length - i)));
            }
            return sb.ToString();
        }
    }

    /// <summary>حالة اشتراك البرنامج على هذا الجهاز.</summary>
    public class LicenseStatus
    {
        public bool IsLicensed { get; set; }
        public DateTime? Expiry { get; set; }
        public int DaysLeft { get; set; }          // للاشتراك أو للفترة التجريبية
        public bool IsTrial { get; set; }
        public bool WasLicensed { get; set; }      // كان عنده اشتراك وانتهى

        public int TrialDaysLeft { get { return IsTrial ? DaysLeft : 0; } }

        /// <summary>هل يُسمح باستخدام البرنامج الآن؟</summary>
        public bool CanUse { get { return IsLicensed || (IsTrial && DaysLeft > 0); } }

        /// <summary>هل نعرض تنبيه "اشتراكك قارب على الانتهاء"؟</summary>
        public bool ShowWarning { get { return !IsLicensed || DaysLeft <= LicenseKey.WarningDays; } }

        public string Description
        {
            get
            {
                if (IsLicensed)
                {
                    string text = "مشترك حتى " + Expiry.Value.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
                    if (DaysLeft <= LicenseKey.WarningDays) text += " - ينتهي بعد " + DaysLeft + " يوم، جدّد اشتراكك";
                    return text;
                }
                if (IsTrial && DaysLeft > 0) return "نسخة تجريبية - متبقٍ " + DaysLeft + " يوم";
                if (WasLicensed) return "انتهى الاشتراك - جدّد للمتابعة";
                return "انتهت الفترة التجريبية - فعّل الاشتراك للمتابعة";
            }
        }

        public static LicenseStatus Evaluate(string licenseKey, string machineCode, string installDate, DateTime today)
        {
            return Evaluate(LicenseKey.EmbeddedPublicKey, licenseKey, machineCode, installDate, today);
        }

        /// <summary>يحسب حالة الاشتراك من المفتاح المحفوظ وتاريخ التثبيت.</summary>
        public static LicenseStatus Evaluate(string publicKey, string licenseKey, string machineCode, string installDate, DateTime today)
        {
            var status = new LicenseStatus();

            DateTime expiry;
            if (LicenseKey.Validate(publicKey, licenseKey, machineCode, out expiry))
            {
                if (expiry.Date >= today.Date)
                {
                    status.IsLicensed = true;
                    status.Expiry = expiry;
                    status.DaysLeft = (int)(expiry.Date - today.Date).TotalDays + 1; // يوم الانتهاء نفسه محسوب
                    return status;
                }
                status.WasLicensed = true;
                status.Expiry = expiry;
                return status;   // اشتراك منتهي: لا نرجع للفترة التجريبية
            }

            DateTime installed;
            if (!DateTime.TryParseExact(installDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out installed))
                installed = today;

            int used = (int)(today.Date - installed.Date).TotalDays;
            status.IsTrial = true;
            status.DaysLeft = Math.Max(0, Math.Min(LicenseKey.TrialDays, LicenseKey.TrialDays - used));
            return status;
        }

        /// <summary>
        /// حماية بسيطة من إرجاع تاريخ الجهاز للخلف: نستخدم أحدث تاريخ شغّل فيه البرنامج.
        /// </summary>
        public static DateTime EffectiveToday(DateTime today, string lastRunDate)
        {
            DateTime last;
            if (DateTime.TryParseExact(lastRunDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out last)
                && last.Date > today.Date)
                return last.Date;
            return today.Date;
        }
    }
}
