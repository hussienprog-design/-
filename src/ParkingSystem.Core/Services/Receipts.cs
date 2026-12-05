using System;
using System.Collections.Generic;
using ParkingSystem.Core.Models;

namespace ParkingSystem.Core.Services
{
    /// <summary>أنواع الأسطر في الإيصال الحراري.</summary>
    public enum ReceiptLineKind
    {
        Logo,        // شعار المنشأة
        Title,       // عنوان كبير في المنتصف
        Center,      // نص عادي في المنتصف
        Big,         // نص كبير جدًا في المنتصف (رقم التذكرة / الإجمالي)
        BoxedBig,    // نص كبير داخل إطار (رقم اللوحة)
        KeyValue,    // عنوان يمين وقيمة يسار
        Total,       // سطر الإجمالي (عريض مع خطوط)
        Separator,   // خط متقطع
        Qr           // رمز QR
    }

    public class ReceiptLine
    {
        public ReceiptLineKind Kind { get; set; }
        public string Text { get; set; }
        public string Value { get; set; }

        public ReceiptLine(ReceiptLineKind kind, string text, string value)
        {
            Kind = kind;
            Text = text;
            Value = value;
        }
    }

    /// <summary>
    /// يبني محتوى الإيصالات كقائمة أسطر (بدون رسم).
    /// الرسم الفعلي على الطابعة يتم في مشروع الواجهة (ThermalPrinter)،
    /// وبهذا الفصل يمكن تغيير شكل الإيصال بسهولة أو اختباره.
    /// </summary>
    public static class ReceiptBuilder
    {
        public static List<ReceiptLine> EntryTicket(Ticket t, AppSettings s)
        {
            var lines = Header(s, false);
            lines.Add(Line(ReceiptLineKind.Title, "تذكرة دخول"));
            lines.Add(Line(ReceiptLineKind.Big, "#" + t.Id));
            lines.Add(Line(ReceiptLineKind.BoxedBig, t.PlateNumber));
            lines.Add(KV("التاريخ", Fmt.Date(t.EntryTime)));
            lines.Add(KV("وقت الدخول", Fmt.Time(t.EntryTime)));
            lines.Add(KV("نوع المركبة", t.VehicleType));
            lines.Add(KV("البوابة", s.GateName));
            lines.Add(KV("الموظف", t.EntryUserName));
            lines.Add(KV("السعر", Fmt.Number(s.FirstHourPrice) + " " + Fmt.Currency + " أول ساعة"));
            lines.Add(Line(ReceiptLineKind.Separator, ""));
            lines.Add(Line(ReceiptLineKind.Qr, t.Code));
            lines.Add(Line(ReceiptLineKind.Center, t.Code));
            lines.Add(Line(ReceiptLineKind.Center, "احتفظ بالتذكرة وقدّمها عند الخروج"));
            if (s.LostTicketFee > 0)
                lines.Add(Line(ReceiptLineKind.Center, "غرامة فقدان التذكرة: " + Fmt.Money(s.LostTicketFee)));
            return lines;
        }

        /// <param name="cashPaid">المبلغ الذي دفعه العميل نقدًا (لطباعة المدفوع والباقي)، أو null.</param>
        public static List<ReceiptLine> ExitInvoice(Ticket t, FeeResult fee, AppSettings s, decimal? cashPaid = null)
        {
            bool withVat = s.VatEnabled && s.VatRate > 0;
            var lines = Header(s, withVat);
            lines.Add(Line(ReceiptLineKind.Title, withVat ? "فاتورة ضريبية مبسطة" : "إيصال خروج"));
            lines.Add(KV("رقم الفاتورة", "INV-" + t.Id.ToString("000000")));
            lines.Add(KV("اللوحة", t.PlateNumber));
            lines.Add(KV("الدخول", Fmt.DateTimeText(t.EntryTime)));
            lines.Add(KV("الخروج", Fmt.DateTimeText(fee.ExitTime)));
            lines.Add(KV("المدة", fee.DurationText));
            if (fee.BilledHours > 0) lines.Add(KV("الساعات المحتسبة", fee.BilledHours.ToString()));
            lines.Add(Line(ReceiptLineKind.Separator, ""));

            if (fee.IsSubscriber) lines.Add(Line(ReceiptLineKind.Center, SubscriptionTypes.HolderText(fee.SubscriptionType)));
            else if (fee.WithinGracePeriod) lines.Add(Line(ReceiptLineKind.Center, "ضمن فترة السماح - بدون رسوم"));

            lines.Add(KV("رسوم الوقوف", Fmt.Number(fee.ParkingFee)));
            if (fee.LostTicketFee > 0) lines.Add(KV("غرامة فقدان التذكرة", Fmt.Number(fee.LostTicketFee)));
            if (withVat)
            {
                lines.Add(KV("المبلغ قبل الضريبة", Fmt.Number(fee.Subtotal)));
                lines.Add(KV("ضريبة القيمة المضافة " + s.VatRate.ToString("0.##") + "%", Fmt.Number(fee.VatAmount)));
            }
            lines.Add(new ReceiptLine(ReceiptLineKind.Total, "الإجمالي", Fmt.Money(fee.Total)));
            lines.Add(KV("طريقة الدفع", PaymentMethods.ToArabic(t.PaymentMethod)));
            if (cashPaid.HasValue && cashPaid.Value > 0 && t.PaymentMethod == PaymentMethods.Cash)
            {
                lines.Add(KV("المدفوع", Fmt.Money(cashPaid.Value)));
                lines.Add(KV("الباقي", Fmt.Money(cashPaid.Value - fee.Total)));
            }
            lines.Add(KV("الكاشير", t.ExitUserName));

            if (withVat && s.PrintZatcaQr)
            {
                lines.Add(Line(ReceiptLineKind.Qr, ZatcaQr.Build(s.BusinessName, s.VatNumber, fee.ExitTime, fee.Total, fee.VatAmount)));
            }
            AddFooter(lines, s);
            return lines;
        }

        public static List<ReceiptLine> SubscriptionReceipt(Subscription sub, AppSettings s)
        {
            bool withVat = s.VatEnabled && s.VatRate > 0;
            var lines = Header(s, withVat);
            string typeName = SubscriptionTypes.ToArabic(sub.SubscriptionType);
            lines.Add(Line(ReceiptLineKind.Title, (withVat && sub.Amount > 0 ? "فاتورة ضريبية مبسطة - " : "إيصال ") + typeName));
            lines.Add(KV("الرقم", "SUB-" + sub.Id.ToString("000000")));
            lines.Add(KV("العميل", sub.CustomerName));
            lines.Add(KV("اللوحة", sub.PlateNumber));
            if (!string.IsNullOrWhiteSpace(sub.SpotNumber)) lines.Add(KV("رقم الموقف", sub.SpotNumber));
            lines.Add(KV("من", Fmt.Date(sub.StartDate)));
            lines.Add(KV("إلى", Fmt.Date(sub.EndDate)));
            lines.Add(Line(ReceiptLineKind.Separator, ""));
            if (withVat)
            {
                lines.Add(KV("المبلغ قبل الضريبة", Fmt.Number(sub.Subtotal)));
                lines.Add(KV("ضريبة القيمة المضافة " + s.VatRate.ToString("0.##") + "%", Fmt.Number(sub.VatAmount)));
            }
            lines.Add(new ReceiptLine(ReceiptLineKind.Total, "الإجمالي", Fmt.Money(sub.Amount)));
            lines.Add(KV("طريقة الدفع", PaymentMethods.ToArabic(sub.PaymentMethod)));
            if (!string.IsNullOrWhiteSpace(sub.Notes)) lines.Add(KV("ملاحظات", sub.Notes));
            if (withVat && s.PrintZatcaQr && sub.Amount > 0)
            {
                lines.Add(Line(ReceiptLineKind.Qr, ZatcaQr.Build(s.BusinessName, s.VatNumber, sub.CreatedAt, sub.Amount, sub.VatAmount)));
            }
            AddFooter(lines, s);
            return lines;
        }

        public static List<ReceiptLine> ShiftReport(ShiftSummary sum, AppSettings s)
        {
            var lines = Header(s, false);
            lines.Add(Line(ReceiptLineKind.Title, "تقرير إقفال الوردية"));
            lines.Add(KV("الموظف", sum.Shift.UserFullName));
            lines.Add(KV("البداية", Fmt.DateTimeText(sum.Shift.StartTime)));
            if (sum.Shift.EndTime.HasValue) lines.Add(KV("النهاية", Fmt.DateTimeText(sum.Shift.EndTime.Value)));
            lines.Add(KV("عدد التذاكر", sum.TicketsCount.ToString()));
            lines.Add(Line(ReceiptLineKind.Separator, ""));
            lines.Add(KV("إيرادات نقدية", Fmt.Number(sum.CashIncome)));
            lines.Add(KV("إيرادات بطاقة", Fmt.Number(sum.CardIncome)));
            lines.Add(KV("مصروفات نقدية", Fmt.Number(sum.CashExpenses)));
            lines.Add(new ReceiptLine(ReceiptLineKind.Total, "المفروض في الدرج", Fmt.Money(sum.ExpectedCash)));
            if (sum.Shift.CountedCash.HasValue)
            {
                lines.Add(KV("المبلغ المعدود", Fmt.Number(sum.Shift.CountedCash.Value)));
                decimal diff = sum.Shift.Difference ?? 0m;
                lines.Add(KV(diff < 0 ? "عجز" : (diff > 0 ? "زيادة" : "الفرق"), Fmt.Number(diff)));
            }
            if (!string.IsNullOrWhiteSpace(sum.Shift.Notes)) lines.Add(KV("ملاحظات", sum.Shift.Notes));
            lines.Add(Line(ReceiptLineKind.Separator, ""));
            lines.Add(Line(ReceiptLineKind.Center, "طُبع في " + Fmt.DateTimeText(DateTime.Now)));
            return lines;
        }

        // ------------------------------------------------------------------

        private static List<ReceiptLine> Header(AppSettings s, bool showVatNumber)
        {
            var lines = new List<ReceiptLine>();
            // مسار فارغ = شعار البرنامج الافتراضي
            if (s.PrintLogo) lines.Add(Line(ReceiptLineKind.Logo, s.LogoPath ?? ""));
            lines.Add(Line(ReceiptLineKind.Title, s.BusinessName));
            if (!string.IsNullOrWhiteSpace(s.BusinessAddress)) lines.Add(Line(ReceiptLineKind.Center, s.BusinessAddress));
            if (!string.IsNullOrWhiteSpace(s.BusinessPhone)) lines.Add(Line(ReceiptLineKind.Center, s.BusinessPhone));
            if (showVatNumber && !string.IsNullOrWhiteSpace(s.VatNumber))
                lines.Add(Line(ReceiptLineKind.Center, "الرقم الضريبي: " + s.VatNumber));
            lines.Add(Line(ReceiptLineKind.Separator, ""));
            return lines;
        }

        private static void AddFooter(List<ReceiptLine> lines, AppSettings s)
        {
            if (!string.IsNullOrWhiteSpace(s.ReceiptFooter))
            {
                lines.Add(Line(ReceiptLineKind.Separator, ""));
                lines.Add(Line(ReceiptLineKind.Center, s.ReceiptFooter));
            }
        }

        private static ReceiptLine Line(ReceiptLineKind kind, string text)
        {
            return new ReceiptLine(kind, text, null);
        }

        private static ReceiptLine KV(string key, string value)
        {
            return new ReceiptLine(ReceiptLineKind.KeyValue, key, value ?? "");
        }
    }
}
