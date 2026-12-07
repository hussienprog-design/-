using System;

namespace ParkingSystem.Core.Models
{
    /// <summary>أدوار المستخدمين في النظام.</summary>
    public static class Roles
    {
        public const string Admin = "Admin";     // مدير: كل الصلاحيات
        public const string Cashier = "Cashier"; // كاشير: البوابة والمصروفات والاشتراكات

        public static string ToArabic(string role)
        {
            return role == Admin ? "مدير" : "كاشير";
        }
    }

    /// <summary>طرق الدفع كما تُحفظ في قاعدة البيانات.</summary>
    public static class PaymentMethods
    {
        public const string Cash = "Cash";
        public const string Card = "Card";
        public const string Subscription = "Subscription";
        public const string Free = "Free";
        public const string Cancelled = "Cancelled";

        public static string ToArabic(string method)
        {
            switch (method)
            {
                case Cash: return "نقدي";
                case Card: return "بطاقة";
                case Subscription: return "اشتراك";
                case Free: return "مجاني";
                case Cancelled: return "ملغاة";
                default: return method ?? "";
            }
        }
    }

    /// <summary>
    /// أنواع الاشتراكات. كلها تعطي دخولًا وخروجًا بدون رسوم طوال المدة:
    ///   Monthly: اشتراك شهري عادي (يوقف في أي موقف فاضي)
    ///   Rental : إيجار موقف ثابت محجوز له (لا يُحسب من المواقف المتاحة حتى لو كان غائبًا)
    ///   Permit : تصريح دخول لزبون أو ضيف (غالبًا مجاني)
    /// </summary>
    public static class SubscriptionTypes
    {
        public const string Monthly = "Monthly";
        public const string Rental = "Rental";
        public const string Permit = "Permit";

        public static readonly string[] All = { Monthly, Rental, Permit };

        public static string ToArabic(string type)
        {
            switch (type)
            {
                case Rental: return "إيجار موقف";
                case Permit: return "تصريح";
                default: return "اشتراك شهري";
            }
        }

        /// <summary>وصف قصير يظهر في إيصال الخروج.</summary>
        public static string HolderText(string type)
        {
            switch (type)
            {
                case Rental: return "مستأجر موقف - بدون رسوم";
                case Permit: return "صاحب تصريح - بدون رسوم";
                default: return "مشترك - بدون رسوم";
            }
        }
    }

    /// <summary>أنواع المركبات المعروضة في شاشة البوابة.</summary>
    public static class VehicleTypes
    {
        public static readonly string[] All = { "سيارة صغيرة", "دفع رباعي", "دراجة نارية", "حافلة صغيرة" };
    }

    /// <summary>
    /// بلد اللوحة. السعر واحد (بالريال اليمني) لكل البلدان،
    /// والبلد للتمييز في التذكرة والتقارير فقط.
    /// </summary>
    public static class PlateCountries
    {
        public const string Yemen = "YE";
        public const string Saudi = "SA";
        public const string Oman = "OM";
        public const string Other = "XX";

        public static readonly string[] All = { Yemen, Saudi, Oman, Other };

        public static string ToArabic(string code)
        {
            switch (code)
            {
                case Saudi: return "سعودية";
                case Oman: return "عمانية";
                case Other: return "أخرى";
                default: return "يمنية";
            }
        }

        /// <summary>يحوّل أي قيمة غير معروفة (أو فارغة) إلى يمنية.</summary>
        public static string Normalize(string code)
        {
            foreach (string c in All) if (c == code) return c;
            return Yemen;
        }

        public static bool IsForeign(string code) { return Normalize(code) != Yemen; }

        /// <summary>أقصى طول لاسم البلد المكتوب يدويًا عند اختيار "أخرى".</summary>
        public const int MaxNameLength = 30;

        /// <summary>اسم البلد للعرض: عند "أخرى" يُعرض الاسم الذي كتبه الموظف إن وُجد.</summary>
        public static string Label(string code, string otherName)
        {
            if (Normalize(code) == Other && !string.IsNullOrWhiteSpace(otherName))
                return otherName.Trim();
            return ToArabic(code);
        }

        /// <summary>اللوحة كما تُطبع: اليمنية بدون إضافة، والأجنبية مع بلدها، مثل: ABC 1234 (سعودية)</summary>
        public static string Display(string plate, string code)
        {
            return Display(plate, code, null);
        }

        public static string Display(string plate, string code, string otherName)
        {
            return IsForeign(code) ? plate + " (" + Label(code, otherName) + ")" : plate;
        }
    }

    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; }
        public string FullName { get; set; }
        public string PasswordHash { get; set; }
        public string Role { get; set; }
        public bool IsActive { get; set; }
        public bool MustChangePassword { get; set; }

        public bool IsAdmin { get { return Role == Roles.Admin; } }
    }

    public class Shift
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string UserFullName { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public decimal? ExpectedCash { get; set; }
        public decimal? CountedCash { get; set; }
        public decimal? Difference { get; set; }
        public string Notes { get; set; }
    }

    public class Ticket
    {
        public int Id { get; set; }
        public string PlateNumber { get; set; }
        public string VehicleType { get; set; }
        public string PlateCountry { get; set; }
        public string PlateCountryName { get; set; }   // اسم البلد عند اختيار "أخرى"
        public DateTime EntryTime { get; set; }
        public DateTime? ExitTime { get; set; }
        public decimal? Amount { get; set; }
        public string PaymentMethod { get; set; }
        public bool IsLostTicket { get; set; }
        public int EntryUserId { get; set; }
        public int? ExitUserId { get; set; }
        public string EntryUserName { get; set; }
        public string ExitUserName { get; set; }

        public bool IsInside { get { return ExitTime == null; } }

        /// <summary>اللوحة مع بلدها إذا لم تكن يمنية.</summary>
        public string PlateDisplay { get { return PlateCountries.Display(PlateNumber, PlateCountry, PlateCountryName); } }

        /// <summary>اسم بلد اللوحة للعرض (يمنية، سعودية، أو الاسم المكتوب عند "أخرى").</summary>
        public string CountryLabel { get { return PlateCountries.Label(PlateCountry, PlateCountryName); } }

        /// <summary>الرمز المطبوع في QR على تذكرة الدخول، مثل T000962</summary>
        public string Code { get { return TicketCode.Format(Id); } }
    }

    public class Expense
    {
        public int Id { get; set; }
        public string Description { get; set; }
        public decimal Amount { get; set; }
        public DateTime ExpenseDate { get; set; }
        public int UserId { get; set; }
        public int? ShiftId { get; set; }
    }

    public class Subscription
    {
        public int Id { get; set; }
        public string PlateNumber { get; set; }
        public string CustomerName { get; set; }
        public string Phone { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; }
        public DateTime CreatedAt { get; set; }
        public int UserId { get; set; }
        public int? ShiftId { get; set; }
        public string SubscriptionType { get; set; } = SubscriptionTypes.Monthly;
        public string SpotNumber { get; set; }
        public string Notes { get; set; }

        public bool IsActiveOn(DateTime day)
        {
            return day.Date >= StartDate.Date && day.Date <= EndDate.Date;
        }
    }

    /// <summary>ملخص الوردية عند إقفالها.</summary>
    public class ShiftSummary
    {
        public Shift Shift { get; set; }
        public int TicketsCount { get; set; }
        public decimal CashIncome { get; set; }
        public decimal CardIncome { get; set; }
        public decimal CashExpenses { get; set; }

        /// <summary>المفروض في الدرج = النقدي - المصروفات النقدية</summary>
        public decimal ExpectedCash { get { return CashIncome - CashExpenses; } }
        public decimal TotalIncome { get { return CashIncome + CardIncome; } }
    }

    /// <summary>ملخص المحاسبة لفترة زمنية (يوم / أسبوع / شهر).</summary>
    public class PeriodSummary
    {
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int TicketsCount { get; set; }
        public decimal TicketsIncome { get; set; }
        public decimal SubscriptionsIncome { get; set; }
        public decimal Expenses { get; set; }
        public decimal CashIncome { get; set; }
        public decimal CardIncome { get; set; }
        public int ForeignCount { get; set; }        // تذاكر لوحات غير يمنية
        public decimal ForeignIncome { get; set; }   // إيرادها

        public decimal TotalIncome { get { return TicketsIncome + SubscriptionsIncome; } }
        public decimal Net { get { return TotalIncome - Expenses; } }
    }

    /// <summary>سطر في "حركة الصندوق": إيراد أو مصروف.</summary>
    public class CashMovement
    {
        public DateTime Time { get; set; }
        public string Kind { get; set; }          // إيراد / مصروف
        public string Description { get; set; }
        public string PaymentMethod { get; set; }
        public decimal Amount { get; set; }       // موجب للإيراد وسالب للمصروف
        public string UserName { get; set; }
    }

    /// <summary>تحويل رقم التذكرة إلى رمز يُطبع في QR والعكس.</summary>
    public static class TicketCode
    {
        public static string Format(int ticketId)
        {
            return "T" + ticketId.ToString("000000");
        }

        /// <summary>يقبل: T000962 أو #962. يرجع false إذا لم يكن النص رمز تذكرة.</summary>
        public static bool TryParse(string text, out int ticketId)
        {
            ticketId = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string t = text.Trim().ToUpperInvariant();
            if (t.StartsWith("T") || t.StartsWith("#"))
            {
                return int.TryParse(t.Substring(1), out ticketId) && ticketId > 0;
            }
            return false;
        }
    }
}
