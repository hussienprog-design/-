using System;
using System.Collections.Generic;
using System.Text;
using ParkingSystem.Core.Data;
using ParkingSystem.Core.Models;
using ParkingSystem.Core.Services;
using Xunit;

namespace ParkingSystem.Tests
{
    /// <summary>اختبارات حاسبة الأسعار.</summary>
    public class PricingTests
    {
        private static readonly DateTime Entry = new DateTime(2026, 12, 4, 17, 40, 0);

        // الإعدادات الافتراضية: 5 ر.ي أول ساعة، 5 لكل ساعة إضافية، حد يومي 40، سماح 10 دقائق، الضريبة 15% شاملة
        private static PricingRules DefaultRules()
        {
            return new AppSettings().ToPricingRules();
        }

        [Fact]
        public void TwoHoursAndHalf_IsBilledAsThreeHours()
        {
            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddMinutes(152), DefaultRules(), false, false);

            Assert.Equal(152, r.TotalMinutes);
            Assert.Equal(3, r.BilledHours);
            Assert.Equal(15.00m, r.Total);
            Assert.Equal(13.04m, r.Subtotal);
            Assert.Equal(1.96m, r.VatAmount);
        }

        [Fact]
        public void WithinGracePeriod_IsFree()
        {
            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddMinutes(10), DefaultRules(), false, false);

            Assert.True(r.WithinGracePeriod);
            Assert.Equal(0m, r.Total);
        }

        [Fact]
        public void JustAfterGrace_PaysFirstHour()
        {
            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddMinutes(11), DefaultRules(), false, false);

            Assert.Equal(1, r.BilledHours);
            Assert.Equal(5m, r.Total);
        }

        [Fact]
        public void LongDay_IsCappedAtDailyMax()
        {
            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddHours(20), DefaultRules(), false, false);

            Assert.Equal(40m, r.Total);
        }

        [Fact]
        public void TwoDaysAndOneHour_IsTwoDailyMaxPlusOneHour()
        {
            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddDays(2).AddMinutes(30), DefaultRules(), false, false);

            Assert.Equal(49, r.BilledHours);
            Assert.Equal(85m, r.Total);
        }

        [Fact]
        public void LostTicket_AddsFee()
        {
            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddMinutes(30), DefaultRules(), true, false);

            Assert.Equal(5m, r.ParkingFee);
            Assert.Equal(50m, r.LostTicketFee);
            Assert.Equal(55m, r.Total);
        }

        [Fact]
        public void Subscriber_PaysNothing_EvenWithLostTicket()
        {
            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddHours(5), DefaultRules(), true, true);

            Assert.True(r.IsSubscriber);
            Assert.Equal(0m, r.Total);
        }

        [Fact]
        public void VatAddedOnTop_WhenPricesExcludeVat()
        {
            PricingRules rules = DefaultRules();
            rules.PricesIncludeVat = false;

            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddMinutes(150), rules, false, false);

            Assert.Equal(15.00m, r.Subtotal);
            Assert.Equal(2.25m, r.VatAmount);
            Assert.Equal(17.25m, r.Total);
        }

        [Fact]
        public void NoVat_WhenVatDisabled()
        {
            PricingRules rules = DefaultRules();
            rules.VatEnabled = false;

            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddMinutes(150), rules, false, false);

            Assert.Equal(0m, r.VatAmount);
            Assert.Equal(15m, r.Total);
        }

        [Fact]
        public void NoDailyMax_WhenZero()
        {
            PricingRules rules = DefaultRules();
            rules.DailyMax = 0;

            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddHours(20), rules, false, false);

            Assert.Equal(100m, r.Total);
        }

        [Fact]
        public void ExitBeforeEntry_IsTreatedAsZeroMinutes()
        {
            FeeResult r = PricingCalculator.Calculate(Entry, Entry.AddMinutes(-5), DefaultRules(), false, false);

            Assert.Equal(0, r.TotalMinutes);
            Assert.Equal(0m, r.Total);
        }

        [Fact]
        public void DurationText_IsReadable()
        {
            Assert.Equal("2 ساعة 32 دقيقة", FeeResult.FormatDuration(152));
            Assert.Equal("1 يوم 1 ساعة 0 دقيقة", FeeResult.FormatDuration(1500));
        }
    }

    /// <summary>اختبارات الأدوات المساعدة.</summary>
    public class HelperTests
    {
        [Fact]
        public void Plate_IsNormalized()
        {
            Assert.Equal("1234 أ ب ج", PlateHelper.Normalize("  ١٢٣٤   أ ب ج "));
            Assert.Equal("1234 أ ب ج", PlateHelper.Normalize("١٢٣٤أبج"));
            Assert.Equal("ABC 123", PlateHelper.Normalize("abc  123"));
            Assert.Equal("123 ABC", PlateHelper.Normalize("123ABC"));
            Assert.Equal("123 ABC", PlateHelper.Normalize("123 abc"));
            Assert.Equal("123 ABC", PlateHelper.Normalize("١٢٣ ABC"));
        }

        [Fact]
        public void TicketCode_RoundTrips()
        {
            int id;
            Assert.Equal("T000962", TicketCode.Format(962));
            Assert.True(TicketCode.TryParse("t000962", out id));
            Assert.Equal(962, id);
            Assert.True(TicketCode.TryParse("#15", out id));
            Assert.Equal(15, id);
            Assert.False(TicketCode.TryParse("1234 أ ب ج", out id));
        }

        [Fact]
        public void ZatcaQr_HasCorrectTlvFields()
        {
            DateTime time = new DateTime(2026, 12, 4, 17, 12, 0, DateTimeKind.Utc);
            string base64 = ZatcaQr.Build("مواقف", "300000000000003", time, 15m, 1.96m);
            byte[] bytes = Convert.FromBase64String(base64);

            var fields = new List<string>();
            int i = 0;
            while (i < bytes.Length)
            {
                int tag = bytes[i];
                int len = bytes[i + 1];
                Assert.Equal(fields.Count + 1, tag);
                fields.Add(Encoding.UTF8.GetString(bytes, i + 2, len));
                i += 2 + len;
            }

            Assert.Equal(5, fields.Count);
            Assert.Equal("مواقف", fields[0]);
            Assert.Equal("300000000000003", fields[1]);
            Assert.Equal("2026-12-04T17:12:00Z", fields[2]);
            Assert.Equal("15.00", fields[3]);
            Assert.Equal("1.96", fields[4]);
        }

        [Fact]
        public void Csv_EscapesCommasAndQuotes()
        {
            Assert.Equal("abc", CsvExporter.Escape("abc"));
            Assert.Equal("\"a,b\"", CsvExporter.Escape("a,b"));
            Assert.Equal("\"say \"\"hi\"\"\"", CsvExporter.Escape("say \"hi\""));
        }

        [Fact]
        public void Settings_RoundTripThroughDictionary()
        {
            var original = new AppSettings { BusinessName = "اختبار", Capacity = 120, FirstHourPrice = 7.5m, VatEnabled = false };
            AppSettings copy = SettingsRepository.FromDictionary(SettingsRepository.ToDictionary(original));

            Assert.Equal("اختبار", copy.BusinessName);
            Assert.Equal(120, copy.Capacity);
            Assert.Equal(7.5m, copy.FirstHourPrice);
            Assert.False(copy.VatEnabled);
        }

        [Fact]
        public void SchemaScript_IsSplitIntoBatches()
        {
            List<string> batches = DatabaseInitializer.SplitBatches(DatabaseInitializer.ReadEmbeddedScript());

            Assert.Equal(7, batches.Count);
            foreach (string b in batches) Assert.DoesNotContain("\nGO", b);
        }
    }

    /// <summary>اختبارات كلمات المرور والترخيص.</summary>
    public class SecurityTests
    {
        [Fact]
        public void Password_HashAndVerify()
        {
            string hash = PasswordHasher.Hash("secret123");

            Assert.True(PasswordHasher.Verify("secret123", hash));
            Assert.False(PasswordHasher.Verify("wrong", hash));
            Assert.NotEqual(hash, PasswordHasher.Hash("secret123")); // ملح مختلف كل مرة
        }

        [Fact]
        public void License_ValidForSameMachineOnly()
        {
            string privateKey, publicKey;
            LicenseKey.CreateKeyPair(out privateKey, out publicKey);
            string machine = LicenseKey.MachineCodeFrom("PC-1|guid-1");
            string other = LicenseKey.MachineCodeFrom("PC-2|guid-2");
            string key = LicenseKey.Generate(privateKey, machine, new DateTime(2030, 1, 1));
            DateTime expiry;

            Assert.True(LicenseKey.Validate(publicKey, key, machine, out expiry));
            Assert.Equal(new DateTime(2030, 1, 1), expiry);
            Assert.False(LicenseKey.Validate(publicKey, key, other, out expiry));
            Assert.False(LicenseKey.Validate(publicKey, key.Replace("2030", "2099"), machine, out expiry));
        }

        [Fact]
        public void License_KeyFromAnotherSellerIsRejected()
        {
            string privateA, publicA, privateB, publicB;
            LicenseKey.CreateKeyPair(out privateA, out publicA);
            LicenseKey.CreateKeyPair(out privateB, out publicB);
            string machine = LicenseKey.MachineCodeFrom("PC-1");
            string forged = LicenseKey.Generate(privateB, machine, new DateTime(2030, 1, 1));
            DateTime expiry;

            Assert.False(LicenseKey.Validate(publicA, forged, machine, out expiry));
            Assert.Equal(publicA, LicenseKey.PublicKeyFromPrivate(privateA));
        }

        [Fact]
        public void License_AcceptsKeyWithSpacesFromWhatsApp()
        {
            string privateKey, publicKey;
            LicenseKey.CreateKeyPair(out privateKey, out publicKey);
            string machine = LicenseKey.MachineCodeFrom("PC-1");
            string key = LicenseKey.Generate(privateKey, machine, new DateTime(2030, 1, 1));
            DateTime expiry;

            Assert.True(LicenseKey.Validate(publicKey, " " + key.Replace("-", "-\n").ToLowerInvariant() + " ", machine, out expiry));
        }

        [Fact]
        public void License_ActiveSubscription_ShowsDaysLeft()
        {
            string privateKey, publicKey;
            LicenseKey.CreateKeyPair(out privateKey, out publicKey);
            string machine = LicenseKey.MachineCodeFrom("PC-1");
            string key = LicenseKey.Generate(privateKey, machine, new DateTime(2026, 12, 10));
            LicenseStatus status = LicenseStatus.Evaluate(publicKey, key, machine, "2026-01-01", new DateTime(2026, 12, 4));

            Assert.True(status.IsLicensed);
            Assert.Equal(7, status.DaysLeft);
            Assert.True(status.ShowWarning);
            Assert.True(status.CanUse);
        }

        [Fact]
        public void License_ExpiredSubscription_DoesNotFallBackToTrial()
        {
            string privateKey, publicKey;
            LicenseKey.CreateKeyPair(out privateKey, out publicKey);
            string machine = LicenseKey.MachineCodeFrom("PC-1");
            string key = LicenseKey.Generate(privateKey, machine, new DateTime(2026, 12, 1));
            LicenseStatus status = LicenseStatus.Evaluate(publicKey, key, machine, "2026-11-30", new DateTime(2026, 12, 4));

            Assert.False(status.IsLicensed);
            Assert.True(status.WasLicensed);
            Assert.False(status.CanUse);
        }

        [Fact]
        public void Trial_IsThirtyDays()
        {
            LicenseStatus fresh = LicenseStatus.Evaluate("", "", "X", "2026-12-01", new DateTime(2026, 12, 4));
            LicenseStatus over = LicenseStatus.Evaluate("", "", "X", "2026-11-01", new DateTime(2026, 12, 4));

            Assert.True(fresh.IsTrial);
            Assert.Equal(27, fresh.DaysLeft);
            Assert.False(over.CanUse);
        }

        [Fact]
        public void MachineCode_IsNormalized()
        {
            Assert.Equal("3F2A-91BC-0D44-7E10", LicenseKey.NormalizeMachineCode(" 3f2a-91bc-0d44-7e10 "));
            Assert.Equal("3F2A-91BC-0D44-7E10", LicenseKey.NormalizeMachineCode("3F2A91BC0D447E10"));
            Assert.Equal("3F2A-91BC-0D44-7E10", LicenseKey.NormalizeMachineCode("٣F2A-٩١BC-٠D44-٧E١٠"));
        }

        [Fact]
        public void ClockMovedBack_UsesLastRunDate()
        {
            Assert.Equal(new DateTime(2026, 12, 20), LicenseStatus.EffectiveToday(new DateTime(2026, 12, 1), "2026-12-20"));
            Assert.Equal(new DateTime(2026, 12, 21), LicenseStatus.EffectiveToday(new DateTime(2026, 12, 21), "2026-12-20"));
        }
    }
}
