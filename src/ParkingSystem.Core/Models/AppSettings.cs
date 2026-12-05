using System;

namespace ParkingSystem.Core.Models
{
    /// <summary>
    /// كل إعدادات النظام في مكان واحد.
    /// تُحفظ في جدول Settings (مفتاح + قيمة)، فيستطيع كل عميل تغييرها من شاشة الإعدادات
    /// بدون تعديل الكود. القيم المكتوبة هنا هي القيم الافتراضية عند أول تشغيل.
    /// </summary>
    public class AppSettings
    {
        // ---------- بيانات المنشأة ----------
        public string BusinessName { get; set; } = "شركة نقرة";
        public string BusinessPhone { get; set; } = "";
        public string BusinessAddress { get; set; } = "";
        public string VatNumber { get; set; } = "";
        public string LogoPath { get; set; } = "";
        public string GateName { get; set; } = "البوابة الرئيسية";

        // ---------- الموقف والأسعار ----------
        public int Capacity { get; set; } = 60;
        public decimal FirstHourPrice { get; set; } = 5m;
        public decimal ExtraHourPrice { get; set; } = 5m;
        public decimal DailyMax { get; set; } = 40m;        // 0 = بدون حد أقصى
        public int GraceMinutes { get; set; } = 10;          // دقائق مجانية في البداية
        public decimal LostTicketFee { get; set; } = 50m;
        public decimal SubscriptionMonthlyPrice { get; set; } = 250m;
        public decimal RentalMonthlyPrice { get; set; } = 300m;     // إيجار موقف ثابت شهريًا

        // ---------- الضريبة ----------
        public bool VatEnabled { get; set; } = true;
        public decimal VatRate { get; set; } = 15m;          // نسبة مئوية
        public bool PricesIncludeVat { get; set; } = true;   // هل الأسعار أعلاه شاملة الضريبة؟

        // ---------- الطابعة والإيصال ----------
        public string PrinterName { get; set; } = "";        // فارغ = الطابعة الافتراضية في ويندوز
        public int PaperWidthMm { get; set; } = 80;          // 80 أو 58
        public bool AutoPrintEntry { get; set; } = true;
        public bool AutoPrintExit { get; set; } = true;
        public bool PrintLogo { get; set; } = true;
        public bool PrintZatcaQr { get; set; } = true;
        public bool PrintPreview { get; set; } = false;      // عرض معاينة بدل الطباعة (للتجربة)
        public string ReceiptFooter { get; set; } = "شكرًا لزيارتكم";

        // ---------- الترخيص والنظام ----------
        public string LicenseKey { get; set; } = "";
        public string LicenseCustomer { get; set; } = "";
        public string InstallDate { get; set; } = "";        // yyyy-MM-dd يُكتب عند أول تشغيل
        public string LastRunDate { get; set; } = "";        // آخر يوم شُغّل فيه البرنامج (حماية من تغيير التاريخ)
        public string BackupFolder { get; set; } = "";

        /// <summary>يجمع إعدادات التسعير في كائن واحد لحاسبة الأسعار.</summary>
        public PricingRules ToPricingRules()
        {
            return new PricingRules
            {
                FirstHourPrice = FirstHourPrice,
                ExtraHourPrice = ExtraHourPrice,
                DailyMax = DailyMax,
                GraceMinutes = GraceMinutes,
                LostTicketFee = LostTicketFee,
                VatEnabled = VatEnabled,
                VatRate = VatRate,
                PricesIncludeVat = PricesIncludeVat
            };
        }
    }

    /// <summary>قواعد التسعير التي تستخدمها حاسبة الأسعار.</summary>
    public class PricingRules
    {
        public decimal FirstHourPrice { get; set; }
        public decimal ExtraHourPrice { get; set; }
        public decimal DailyMax { get; set; }
        public int GraceMinutes { get; set; }
        public decimal LostTicketFee { get; set; }
        public bool VatEnabled { get; set; }
        public decimal VatRate { get; set; }
        public bool PricesIncludeVat { get; set; }
    }

    /// <summary>نتيجة حساب المبلغ عند خروج مركبة.</summary>
    public class FeeResult
    {
        public DateTime EntryTime { get; set; }
        public DateTime ExitTime { get; set; }
        public int TotalMinutes { get; set; }
        public int BilledHours { get; set; }
        public decimal ParkingFee { get; set; }    // رسوم الوقوف قبل غرامة الفقدان
        public decimal LostTicketFee { get; set; }
        public decimal Subtotal { get; set; }      // قبل الضريبة
        public decimal VatAmount { get; set; }
        public decimal Total { get; set; }         // المطلوب من العميل
        public bool IsSubscriber { get; set; }
        public string SubscriptionType { get; set; }   // نوع الاشتراك إذا كان مشتركًا
        public bool WithinGracePeriod { get; set; }

        /// <summary>المدة بصيغة مقروءة، مثل: 2 ساعة 32 دقيقة</summary>
        public string DurationText
        {
            get { return FormatDuration(TotalMinutes); }
        }

        public static string FormatDuration(int minutes)
        {
            if (minutes < 0) minutes = 0;
            int days = minutes / 1440;
            int hours = (minutes % 1440) / 60;
            int mins = minutes % 60;
            string text = "";
            if (days > 0) text += days + " يوم ";
            if (hours > 0) text += hours + " ساعة ";
            text += mins + " دقيقة";
            return text.Trim();
        }
    }
}
