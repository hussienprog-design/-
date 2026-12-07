using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using ParkingSystem.Core.Data;
using ParkingSystem.Core.Models;

namespace ParkingSystem.Core.Services
{
    /// <summary>
    /// خطأ متوقع في منطق العمل (مثل: الموقف ممتلئ). رسالته تُعرض للمستخدم مباشرة.
    /// </summary>
    public class BusinessException : Exception
    {
        public BusinessException(string message) : base(message) { }
    }

    /// <summary>
    /// قلب النظام: تسجيل دخول المركبات وخروجها.
    /// الشاشات تستدعي هذه الدوال فقط ولا تكتب SQL بنفسها.
    /// </summary>
    public class ParkingService
    {
        private readonly TicketRepository tickets = new TicketRepository();
        private readonly SubscriptionRepository subscriptions = new SubscriptionRepository();

        /// <summary>
        /// عدد المواقف المتاحة الآن =
        ///   السعة - المركبات داخل الموقف - المواقف المؤجَّرة المحجوزة (سيارتها غير موجودة حاليًا).
        /// </summary>
        public int GetAvailableSpaces()
        {
            int available = Session.Settings.Capacity - tickets.CountInside()
                            - subscriptions.CountReservedEmptyRentals(DateTime.Today);
            return available < 0 ? 0 : available;
        }

        public List<Ticket> GetVehiclesInside()
        {
            return tickets.GetInside();
        }

        /// <summary>تسجيل دخول مركبة بلوحة يمنية.</summary>
        public Ticket RegisterEntry(string plateInput, string vehicleType)
        {
            return RegisterEntry(plateInput, vehicleType, PlateCountries.Yemen);
        }

        /// <summary>تسجيل دخول مركبة. يرجع التذكرة الجديدة لطباعتها.</summary>
        /// <param name="country">بلد اللوحة (YE / SA / OM / XX). السعر واحد للجميع.</param>
        public Ticket RegisterEntry(string plateInput, string vehicleType, string country)
        {
            return RegisterEntry(plateInput, vehicleType, country, null);
        }

        /// <param name="countryName">اسم البلد إذا اختير "أخرى" (مطلوب في هذه الحالة).</param>
        public Ticket RegisterEntry(string plateInput, string vehicleType, string country, string countryName)
        {
            country = PlateCountries.Normalize(country);
            countryName = country == PlateCountries.Other && countryName != null ? countryName.Trim() : null;
            if (country == PlateCountries.Other)
            {
                if (string.IsNullOrEmpty(countryName))
                    throw new BusinessException("اكتب اسم بلد اللوحة في المربع بجانب \"أخرى\".");
                if (countryName.Length > PlateCountries.MaxNameLength)
                    throw new BusinessException("اسم البلد طويل، اكتبه في " + PlateCountries.MaxNameLength + " حرفًا أو أقل.");
            }
            string plate = PlateHelper.Normalize(plateInput);
            if (!PlateHelper.IsValid(plate))
                throw new BusinessException("اكتب رقم اللوحة بشكل صحيح.");

            if (string.IsNullOrWhiteSpace(vehicleType))
                vehicleType = VehicleTypes.All[0];

            foreach (Ticket existing in tickets.GetOpenByPlate(plate))
            {
                if (existing.PlateCountry == country)
                    throw new BusinessException("هذه المركبة مسجلة داخل الموقف بالفعل (تذكرة #" + existing.Id + ").");
            }

            // مستأجر الموقف له مكان محجوز، فيدخل حتى لو كان الموقف ممتلئًا
            Subscription sub = subscriptions.GetActive(plate, DateTime.Today);
            bool hasReservedSpot = sub != null && sub.SubscriptionType == SubscriptionTypes.Rental;
            if (!hasReservedSpot && GetAvailableSpaces() <= 0)
                throw new BusinessException("الموقف ممتلئ، لا توجد مواقف متاحة.");

            int id;
            try
            {
                id = tickets.Insert(plate, vehicleType, country, countryName, DateTime.Now, Session.CurrentUser.Id, Session.ShiftId);
            }
            catch (SqlException ex)
            {
                // 2601 / 2627 = تكرار قيمة فريدة (سُجّلت نفس اللوحة من بوابة أخرى في نفس اللحظة)
                if (ex.Number == 2601 || ex.Number == 2627)
                    throw new BusinessException("هذه المركبة مسجلة داخل الموقف بالفعل.");
                throw;
            }

            return tickets.GetById(id);
        }

        /// <summary>
        /// البحث عن مركبة داخل الموقف لإخراجها.
        /// يقبل: رقم اللوحة، أو رمز التذكرة المقروء من QR مثل T000962، أو #962.
        /// </summary>
        public Ticket FindVehicleInside(string input)
        {
            return FindVehicleInside(input, null);
        }

        /// <param name="country">
        /// بلد اللوحة المختار في الشاشة. يُستخدم فقط إذا كان داخل الموقف أكثر من مركبة
        /// بنفس الرقم من بلدان مختلفة؛ وإذا كانت مركبة واحدة تخرج مهما كان البلد المختار.
        /// </param>
        public Ticket FindVehicleInside(string input, string country)
        {
            if (string.IsNullOrWhiteSpace(input))
                throw new BusinessException("اكتب رقم اللوحة أو امسح رمز التذكرة.");

            int ticketId;
            Ticket ticket;
            if (TicketCode.TryParse(input, out ticketId))
            {
                ticket = tickets.GetById(ticketId);
                if (ticket == null) throw new BusinessException("لا توجد تذكرة بهذا الرقم.");
                if (!ticket.IsInside) throw new BusinessException("هذه التذكرة تم إغلاقها مسبقًا.");
                return ticket;
            }

            List<Ticket> found = tickets.GetOpenByPlate(PlateHelper.Normalize(input));
            if (found.Count == 0)
                throw new BusinessException("لا توجد مركبة بهذه اللوحة داخل الموقف.");
            if (found.Count == 1)
                return found[0];

            // نفس الرقم من أكثر من بلد: نأخذ البلد المختار
            if (country != null)
            {
                string code = PlateCountries.Normalize(country);
                foreach (Ticket t in found)
                    if (t.PlateCountry == code) return t;
            }
            throw new BusinessException("يوجد أكثر من مركبة بهذا الرقم من بلدان مختلفة. اختر بلد اللوحة ثم أعد المحاولة، أو امسح رمز التذكرة.");
        }

        /// <summary>هل للوحة اشتراك ساري في هذا اليوم؟</summary>
        public Subscription GetActiveSubscription(string plate, DateTime day)
        {
            return subscriptions.GetActive(PlateHelper.Normalize(plate), day);
        }

        /// <summary>حساب المبلغ قبل الخروج (بدون حفظ شيء).</summary>
        public FeeResult CalculateFee(Ticket ticket, DateTime exitTime, bool lostTicket)
        {
            Subscription sub = GetActiveSubscription(ticket.PlateNumber, exitTime);
            FeeResult fee = PricingCalculator.Calculate(ticket.EntryTime, exitTime, Session.Settings.ToPricingRules(),
                                                        lostTicket, sub != null);
            if (sub != null) fee.SubscriptionType = sub.SubscriptionType;
            return fee;
        }

        /// <summary>
        /// تأكيد الخروج وحفظ الدفع.
        /// paymentMethod: Cash أو Card. إذا كان المبلغ صفرًا تُحفظ تلقائيًا كاشتراك أو مجاني.
        /// </summary>
        public Ticket CompleteExit(Ticket ticket, FeeResult fee, string paymentMethod, bool lostTicket)
        {
            string method = paymentMethod;
            if (fee.Total <= 0)
                method = fee.IsSubscriber ? PaymentMethods.Subscription : PaymentMethods.Free;
            else if (method != PaymentMethods.Cash && method != PaymentMethods.Card)
                throw new BusinessException("اختر طريقة الدفع.");

            bool ok = tickets.CompleteExit(ticket.Id, fee.ExitTime, fee.Total,
                                           method, lostTicket, Session.CurrentUser.Id, Session.ShiftId);
            if (!ok)
                throw new BusinessException("تم تسجيل خروج هذه المركبة مسبقًا.");

            return tickets.GetById(ticket.Id);
        }

        /// <summary>إلغاء تذكرة دخلت بالخطأ (للمدير فقط). لا يُحتسب لها أي مبلغ.</summary>
        public void CancelTicket(Ticket ticket)
        {
            if (!Session.IsAdmin)
                throw new BusinessException("إلغاء التذاكر من صلاحيات المدير فقط.");

            bool ok = tickets.CompleteExit(ticket.Id, DateTime.Now, 0m, PaymentMethods.Cancelled, false,
                                           Session.CurrentUser.Id, Session.ShiftId);
            if (!ok)
                throw new BusinessException("هذه التذكرة مغلقة بالفعل.");
        }
    }

    /// <summary>تسجيل الدخول، المستخدمون، وكلمات المرور.</summary>
    public class AuthService
    {
        private readonly UserRepository users = new UserRepository();
        private readonly ShiftRepository shifts = new ShiftRepository();

        /// <summary>يتحقق من اسم المستخدم وكلمة المرور، ثم يفتح وردية (أو يكمل الوردية المفتوحة).</summary>
        public User Login(string username, string password)
        {
            User user = users.GetByUsername((username ?? "").Trim());
            if (user == null || !PasswordHasher.Verify(password, user.PasswordHash))
                throw new BusinessException("اسم المستخدم أو كلمة المرور غير صحيحة.");
            if (!user.IsActive)
                throw new BusinessException("هذا الحساب موقوف. راجع مدير النظام.");

            Session.CurrentUser = user;
            Shift shift = shifts.GetOpenShift(user.Id);
            if (shift == null)
            {
                int id = shifts.Open(user.Id, DateTime.Now);
                shift = shifts.GetById(id);
            }
            Session.CurrentShift = shift;
            return user;
        }

        public void ChangePassword(User user, string newPassword)
        {
            ValidatePassword(newPassword);
            string hash = PasswordHasher.Hash(newPassword);
            users.UpdatePassword(user.Id, hash, false);
            user.PasswordHash = hash;
            user.MustChangePassword = false;
        }

        public List<User> GetUsers()
        {
            return users.GetAll();
        }

        public void AddUser(string username, string fullName, string password, string role)
        {
            username = (username ?? "").Trim();
            fullName = (fullName ?? "").Trim();
            if (username.Length < 3) throw new BusinessException("اسم المستخدم يجب أن يكون 3 أحرف على الأقل.");
            if (fullName.Length == 0) throw new BusinessException("اكتب الاسم الكامل.");
            if (users.UsernameExists(username)) throw new BusinessException("اسم المستخدم موجود مسبقًا.");
            ValidatePassword(password);

            users.Add(new User
            {
                Username = username,
                FullName = fullName,
                PasswordHash = PasswordHasher.Hash(password),
                Role = role == Roles.Admin ? Roles.Admin : Roles.Cashier,
                IsActive = true,
                MustChangePassword = false
            });
        }

        public void UpdateUser(User user)
        {
            if (string.IsNullOrWhiteSpace(user.FullName)) throw new BusinessException("اكتب الاسم الكامل.");

            // لا نسمح بأن يبقى النظام بدون مدير نشط
            bool stillActiveAdmin = user.IsActive && user.Role == Roles.Admin;
            if (!stillActiveAdmin && users.CountActiveAdminsExcept(user.Id) == 0)
                throw new BusinessException("يجب أن يبقى مدير واحد نشط على الأقل.");

            if (Session.CurrentUser != null && user.Id == Session.CurrentUser.Id && !user.IsActive)
                throw new BusinessException("لا يمكنك إيقاف حسابك وأنت مسجّل الدخول.");

            users.Update(user);
        }

        public void ResetPassword(User user, string newPassword)
        {
            ValidatePassword(newPassword);
            users.UpdatePassword(user.Id, PasswordHasher.Hash(newPassword), true);
        }

        private static void ValidatePassword(string password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < 6)
                throw new BusinessException("كلمة المرور يجب أن تكون 6 أحرف على الأقل.");
        }
    }

    /// <summary>الورديات، المصروفات، الاشتراكات، والتقارير المحاسبية.</summary>
    public class AccountingService
    {
        private readonly ShiftRepository shifts = new ShiftRepository();
        private readonly ExpenseRepository expenses = new ExpenseRepository();
        private readonly SubscriptionRepository subscriptions = new SubscriptionRepository();
        private readonly ReportRepository reports = new ReportRepository();

        public ShiftSummary GetCurrentShiftSummary()
        {
            Shift shift = shifts.GetById(Session.CurrentShift.Id);
            return reports.GetShiftSummary(shift);
        }

        /// <summary>إقفال الوردية الحالية بعد عدّ النقود في الدرج.</summary>
        public ShiftSummary CloseCurrentShift(decimal countedCash, string notes)
        {
            if (countedCash < 0) throw new BusinessException("المبلغ المعدود لا يمكن أن يكون سالبًا.");

            ShiftSummary summary = GetCurrentShiftSummary();
            DateTime end = DateTime.Now;
            if (!shifts.Close(summary.Shift.Id, end, summary.ExpectedCash, countedCash, notes))
                throw new BusinessException("هذه الوردية مغلقة مسبقًا.");

            summary.Shift = shifts.GetById(summary.Shift.Id);
            return summary;
        }

        public void AddExpense(string description, decimal amount)
        {
            description = (description ?? "").Trim();
            if (description.Length == 0) throw new BusinessException("اكتب وصف المصروف.");
            if (amount <= 0) throw new BusinessException("المبلغ يجب أن يكون أكبر من صفر.");

            expenses.Add(new Expense
            {
                Description = description,
                Amount = PricingCalculator.Round(amount),
                ExpenseDate = DateTime.Now,
                UserId = Session.CurrentUser.Id,
                ShiftId = Session.ShiftId
            });
        }

        public List<Subscription> GetSubscriptions()
        {
            return subscriptions.GetAll();
        }

        /// <summary>
        /// إضافة اشتراك أو إيجار موقف أو تصريح.
        /// إذا كان المبلغ صفرًا (مثل تصريح مجاني) تُحفظ طريقة الدفع "مجاني".
        /// </summary>
        public Subscription AddSubscription(string plateInput, string customerName, string phone,
                                            DateTime start, DateTime end, decimal price, string paymentMethod)
        {
            return AddSubscription(SubscriptionTypes.Monthly, plateInput, customerName, phone, start, end,
                                   price, paymentMethod, null, null);
        }

        public Subscription AddSubscription(string type, string plateInput, string customerName, string phone,
                                            DateTime start, DateTime end, decimal price, string paymentMethod,
                                            string spotNumber, string notes)
        {
            if (Array.IndexOf(SubscriptionTypes.All, type) < 0) type = SubscriptionTypes.Monthly;
            if (price == 0) paymentMethod = PaymentMethods.Free;
            string plate = PlateHelper.Normalize(plateInput);
            if (!PlateHelper.IsValid(plate)) throw new BusinessException("اكتب رقم اللوحة بشكل صحيح.");
            customerName = (customerName ?? "").Trim();
            if (customerName.Length == 0) throw new BusinessException("اكتب اسم العميل.");
            if (end.Date < start.Date) throw new BusinessException("تاريخ النهاية يجب أن يكون بعد تاريخ البداية.");
            if (price < 0) throw new BusinessException("المبلغ لا يمكن أن يكون سالبًا.");
            if (paymentMethod != PaymentMethods.Cash && paymentMethod != PaymentMethods.Card && paymentMethod != PaymentMethods.Free)
                throw new BusinessException("اختر طريقة الدفع.");
            if (type == SubscriptionTypes.Rental && string.IsNullOrWhiteSpace(spotNumber))
                throw new BusinessException("اكتب رقم الموقف المؤجَّر.");

            decimal total = PricingCalculator.Round(price);

            var s = new Subscription
            {
                PlateNumber = plate,
                CustomerName = customerName,
                Phone = (phone ?? "").Trim(),
                StartDate = start.Date,
                EndDate = end.Date,
                Amount = total,
                PaymentMethod = paymentMethod,
                CreatedAt = DateTime.Now,
                UserId = Session.CurrentUser.Id,
                ShiftId = Session.ShiftId,
                SubscriptionType = type,
                SpotNumber = (spotNumber ?? "").Trim(),
                Notes = (notes ?? "").Trim()
            };
            s.Id = subscriptions.Add(s);
            return s;
        }

        public PeriodSummary GetPeriodSummary(DateTime from, DateTime to)
        {
            return reports.GetPeriodSummary(from, to);
        }

        public List<CashMovement> GetMovements(DateTime from, DateTime to)
        {
            return reports.GetMovements(from, to);
        }

        public List<Shift> GetClosedShifts(DateTime from, DateTime to)
        {
            return shifts.GetClosedShifts(from, to);
        }
    }
}
