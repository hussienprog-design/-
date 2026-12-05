using System;
using System.Globalization;
using System.Text;
using ParkingSystem.Core.Services;

namespace LicenseGenerator
{
    /// <summary>
    /// مولّد مفاتيح التفعيل (للبائع فقط).
    /// 1) العميل يرسل لك "رمز الجهاز" من شاشة التفعيل.
    /// 2) شغّل هذه الأداة، الصق الرمز، واختر تاريخ الانتهاء.
    /// 3) أرسل المفتاح الناتج للعميل.
    /// </summary>
    internal static class Program
    {
        private static void Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
            Console.WriteLine("=== مولد مفاتيح نظام مواقف لشركة نقرة ===");
            Console.WriteLine();

            while (true)
            {
                Console.Write("رمز الجهاز (مثل 3F2A-91BC-0D44-7E10) أو اتركه فارغًا للخروج: ");
                string machine = (Console.ReadLine() ?? "").Trim();
                if (machine.Length == 0) return;

                Console.Write("تاريخ الانتهاء yyyy-MM-dd (اتركه فارغًا لترخيص دائم): ");
                string expiryText = (Console.ReadLine() ?? "").Trim();

                DateTime? expiry = null;
                if (expiryText.Length > 0)
                {
                    DateTime date;
                    if (!DateTime.TryParseExact(expiryText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
                    {
                        Console.WriteLine("تاريخ غير صحيح.\n");
                        continue;
                    }
                    expiry = date;
                }

                string key = LicenseKey.Generate(machine, expiry);
                Console.WriteLine();
                Console.WriteLine("مفتاح التفعيل:  " + key);
                Console.WriteLine(expiry.HasValue ? "ينتهي في: " + expiry.Value.ToString("yyyy-MM-dd") : "ترخيص دائم");
                Console.WriteLine();
            }
        }
    }
}
