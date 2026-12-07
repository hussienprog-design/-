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

            result.Total = Round(parkingFee + result.LostTicketFee);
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

        public static decimal Round(decimal value)
        {
            return Math.Round(value, 2, MidpointRounding.AwayFromZero);
        }
    }
}
