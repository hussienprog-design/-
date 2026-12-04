using System;
using ParkingSystem.Core.Models;

namespace ParkingSystem.Core.Services
{
    /// <summary>
    /// حاسبة الأسعار. لا تتعامل مع قاعدة البيانات أبدًا، فقط حسابات،
    /// لذلك يسهل اختبارها (انظر مشروع الاختبارات).
    ///
    /// طريقة الحساب:
    ///   1) المدة بالدقائق (تُقرَّب للأعلى).
    ///   2) إذا كانت المدة ضمن فترة السماح = مجاني.
    ///   3) الساعات تُقرَّب للأعلى: ساعة وعشر دقائق = ساعتان.
    ///   4) السعر = سعر أول ساعة + (عدد الساعات - 1) × سعر الساعة الإضافية.
    ///   5) لا يتجاوز سعر اليوم الواحد "الحد الأقصى اليومي" (إذا كان أكبر من صفر).
    ///   6) تُضاف غرامة فقدان التذكرة إن وجدت.
    ///   7) تُحسب الضريبة (شاملة أو مضافة حسب الإعدادات).
    /// </summary>
    public static class PricingCalculator
    {
        private const int MinutesPerDay = 24 * 60;

        public static FeeResult Calculate(DateTime entry, DateTime exit, PricingRules rules,
                                          bool lostTicket, bool isSubscriber)
        {
            if (rules == null) throw new ArgumentNullException("rules");

            var result = new FeeResult
            {
                EntryTime = entry,
                ExitTime = exit,
                IsSubscriber = isSubscriber
            };

            // 1) المدة بالدقائق، تقريب للأعلى (دقيقة و5 ثوانٍ = دقيقتان)
            double rawMinutes = (exit - entry).TotalMinutes;
            int minutes = rawMinutes <= 0 ? 0 : (int)Math.Ceiling(rawMinutes);
            result.TotalMinutes = minutes;

            decimal parkingFee = 0m;

            if (isSubscriber)
            {
                // المشترك لا يدفع شيئًا
                parkingFee = 0m;
            }
            else if (minutes <= rules.GraceMinutes)
            {
                // 2) ضمن فترة السماح
                result.WithinGracePeriod = true;
                parkingFee = 0m;
            }
            else
            {
                int fullDays = minutes / MinutesPerDay;
                int remainingMinutes = minutes % MinutesPerDay;
                int remainingHours = (int)Math.Ceiling(remainingMinutes / 60.0);

                parkingFee = fullDays * PriceOfFullDay(rules) + PriceOfHours(remainingHours, rules);
                result.BilledHours = fullDays * 24 + remainingHours;
            }

            result.ParkingFee = parkingFee;
            result.LostTicketFee = (lostTicket && !isSubscriber) ? rules.LostTicketFee : 0m;

            decimal gross = parkingFee + result.LostTicketFee;
            ApplyVat(gross, rules, result);
            return result;
        }

        /// <summary>سعر عدد من الساعات داخل يوم واحد مع مراعاة الحد الأقصى اليومي.</summary>
        public static decimal PriceOfHours(int hours, PricingRules rules)
        {
            if (hours <= 0) return 0m;
            decimal price = rules.FirstHourPrice + (hours - 1) * rules.ExtraHourPrice;
            if (rules.DailyMax > 0 && price > rules.DailyMax) price = rules.DailyMax;
            return price;
        }

        /// <summary>سعر يوم كامل (24 ساعة).</summary>
        public static decimal PriceOfFullDay(PricingRules rules)
        {
            return PriceOfHours(24, rules);
        }

        /// <summary>يحسب الضريبة ويملأ Subtotal و VatAmount و Total.</summary>
        public static void ApplyVat(decimal amount, PricingRules rules, FeeResult result)
        {
            decimal subtotal, vat, total;
            SplitVat(amount, rules, out subtotal, out vat, out total);
            result.Subtotal = subtotal;
            result.VatAmount = vat;
            result.Total = total;
        }

        /// <summary>
        /// يفصل المبلغ إلى (قبل الضريبة + الضريبة = الإجمالي).
        /// يُستخدم أيضًا لحساب ضريبة الاشتراكات.
        /// </summary>
        public static void SplitVat(decimal amount, PricingRules rules,
                                    out decimal subtotal, out decimal vat, out decimal total)
        {
            if (amount < 0) amount = 0;

            if (!rules.VatEnabled || rules.VatRate <= 0)
            {
                subtotal = Round(amount);
                vat = 0m;
                total = subtotal;
                return;
            }

            decimal rate = rules.VatRate / 100m;

            if (rules.PricesIncludeVat)
            {
                // السعر شامل الضريبة: نستخرج الضريبة من داخله
                total = Round(amount);
                subtotal = Round(total / (1 + rate));
                vat = total - subtotal;
            }
            else
            {
                // السعر بدون ضريبة: نضيف الضريبة فوقه
                subtotal = Round(amount);
                vat = Round(subtotal * rate);
                total = subtotal + vat;
            }
        }

        public static decimal Round(decimal value)
        {
            return Math.Round(value, 2, MidpointRounding.AwayFromZero);
        }
    }
}
