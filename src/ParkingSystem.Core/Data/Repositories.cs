using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using ParkingSystem.Core.Models;

namespace ParkingSystem.Core.Data
{
    // =====================================================================
    // ملاحظة: عمودا Subtotal و VatAmount باقيان في الجدولين للتوافق مع البيانات القديمة،
    // لكن النظام لم يعد يستخدم الضريبة: يُكتب فيهما (المبلغ) و (0).
    // =====================================================================
    // كل Repository مسؤول عن جدول واحد: يحتوي جمل SQL الخاصة به ودوال بسيطة.
    // جمل SQL مكتوبة كثوابت (const) في أعلى كل كلاس ليسهل قراءتها ومراجعتها.
    // =====================================================================

    /// <summary>جدول المستخدمين.</summary>
    public class UserRepository
    {
        public const string SelectAllSql =
            "SELECT Id, Username, FullName, PasswordHash, Role, IsActive, MustChangePassword FROM dbo.Users ORDER BY Id";

        public const string SelectByUsernameSql =
            "SELECT Id, Username, FullName, PasswordHash, Role, IsActive, MustChangePassword FROM dbo.Users WHERE Username = @username";

        public const string InsertSql =
            @"INSERT INTO dbo.Users (Username, FullName, PasswordHash, Role, IsActive, MustChangePassword)
              OUTPUT INSERTED.Id
              VALUES (@username, @fullName, @hash, @role, @isActive, @mustChange)";

        public const string UpdateSql =
            "UPDATE dbo.Users SET FullName = @fullName, Role = @role, IsActive = @isActive WHERE Id = @id";

        public const string UpdatePasswordSql =
            "UPDATE dbo.Users SET PasswordHash = @hash, MustChangePassword = @mustChange WHERE Id = @id";

        public const string CountUsersSql = "SELECT COUNT(*) FROM dbo.Users";

        public const string CountActiveAdminsExceptSql =
            "SELECT COUNT(*) FROM dbo.Users WHERE Role = N'Admin' AND IsActive = 1 AND Id <> @id";

        public const string UsernameExistsSql = "SELECT COUNT(*) FROM dbo.Users WHERE Username = @username";

        public List<User> GetAll()
        {
            return Db.Query(SelectAllSql, Map);
        }

        public User GetByUsername(string username)
        {
            return Db.QuerySingle(SelectByUsernameSql, Map, Db.P("@username", username));
        }

        public int Add(User user)
        {
            return Convert.ToInt32(Db.Scalar(InsertSql,
                Db.P("@username", user.Username),
                Db.P("@fullName", user.FullName),
                Db.P("@hash", user.PasswordHash),
                Db.P("@role", user.Role),
                Db.P("@isActive", user.IsActive),
                Db.P("@mustChange", user.MustChangePassword)));
        }

        public void Update(User user)
        {
            Db.Execute(UpdateSql,
                Db.P("@fullName", user.FullName),
                Db.P("@role", user.Role),
                Db.P("@isActive", user.IsActive),
                Db.P("@id", user.Id));
        }

        public void UpdatePassword(int userId, string hash, bool mustChange)
        {
            Db.Execute(UpdatePasswordSql, Db.P("@hash", hash), Db.P("@mustChange", mustChange), Db.P("@id", userId));
        }

        public int Count()
        {
            return Db.ScalarInt(CountUsersSql);
        }

        public int CountActiveAdminsExcept(int userId)
        {
            return Db.ScalarInt(CountActiveAdminsExceptSql, Db.P("@id", userId));
        }

        public bool UsernameExists(string username)
        {
            return Db.ScalarInt(UsernameExistsSql, Db.P("@username", username)) > 0;
        }

        private static User Map(SqlDataReader r)
        {
            return new User
            {
                Id = Db.GetInt(r, "Id"),
                Username = Db.GetString(r, "Username"),
                FullName = Db.GetString(r, "FullName"),
                PasswordHash = Db.GetString(r, "PasswordHash"),
                Role = Db.GetString(r, "Role"),
                IsActive = Db.GetBool(r, "IsActive"),
                MustChangePassword = Db.GetBool(r, "MustChangePassword")
            };
        }
    }

    /// <summary>جدول الورديات.</summary>
    public class ShiftRepository
    {
        private const string SelectColumns =
            @"SELECT s.Id, s.UserId, u.FullName AS UserFullName, s.StartTime, s.EndTime,
                     s.ExpectedCash, s.CountedCash, s.Difference, s.Notes
              FROM dbo.Shifts s
              INNER JOIN dbo.Users u ON u.Id = s.UserId ";

        public const string SelectOpenByUserSql =
            SelectColumns + "WHERE s.UserId = @userId AND s.EndTime IS NULL ORDER BY s.Id DESC";

        public const string SelectByIdSql = SelectColumns + "WHERE s.Id = @id";

        public const string SelectClosedInPeriodSql =
            SelectColumns + "WHERE s.EndTime IS NOT NULL AND s.EndTime >= @from AND s.EndTime < @to ORDER BY s.EndTime DESC";

        public const string InsertSql =
            "INSERT INTO dbo.Shifts (UserId, StartTime) OUTPUT INSERTED.Id VALUES (@userId, @start)";

        public const string CloseSql =
            @"UPDATE dbo.Shifts
              SET EndTime = @end, ExpectedCash = @expected, CountedCash = @counted, Difference = @difference, Notes = @notes
              WHERE Id = @id AND EndTime IS NULL";

        public Shift GetOpenShift(int userId)
        {
            return Db.QuerySingle(SelectOpenByUserSql, Map, Db.P("@userId", userId));
        }

        public Shift GetById(int id)
        {
            return Db.QuerySingle(SelectByIdSql, Map, Db.P("@id", id));
        }

        public List<Shift> GetClosedShifts(DateTime from, DateTime to)
        {
            return Db.Query(SelectClosedInPeriodSql, Map, Db.P("@from", from), Db.P("@to", to));
        }

        public int Open(int userId, DateTime start)
        {
            return Convert.ToInt32(Db.Scalar(InsertSql, Db.P("@userId", userId), Db.P("@start", start)));
        }

        public bool Close(int shiftId, DateTime end, decimal expected, decimal counted, string notes)
        {
            int rows = Db.Execute(CloseSql,
                Db.P("@end", end),
                Db.P("@expected", expected),
                Db.P("@counted", counted),
                Db.P("@difference", counted - expected),
                Db.P("@notes", notes),
                Db.P("@id", shiftId));
            return rows == 1;
        }

        private static Shift Map(SqlDataReader r)
        {
            return new Shift
            {
                Id = Db.GetInt(r, "Id"),
                UserId = Db.GetInt(r, "UserId"),
                UserFullName = Db.GetString(r, "UserFullName"),
                StartTime = Db.GetDateTime(r, "StartTime"),
                EndTime = Db.GetNullableDateTime(r, "EndTime"),
                ExpectedCash = Db.GetNullableDecimal(r, "ExpectedCash"),
                CountedCash = Db.GetNullableDecimal(r, "CountedCash"),
                Difference = Db.GetNullableDecimal(r, "Difference"),
                Notes = Db.GetString(r, "Notes")
            };
        }
    }

    /// <summary>جدول التذاكر (دخول وخروج المركبات).</summary>
    public class TicketRepository
    {
        private const string SelectColumns =
            @"SELECT t.Id, t.PlateNumber, t.VehicleType, t.PlateCountry, t.PlateCountryName, t.EntryTime, t.ExitTime,
                     t.Amount, t.PaymentMethod, t.IsLostTicket, t.EntryUserId, t.ExitUserId,
                     eu.FullName AS EntryUserName, xu.FullName AS ExitUserName
              FROM dbo.Tickets t
              INNER JOIN dbo.Users eu ON eu.Id = t.EntryUserId
              LEFT JOIN dbo.Users xu ON xu.Id = t.ExitUserId ";

        public const string SelectByIdSql = SelectColumns + "WHERE t.Id = @id";

        // قد تكون أكثر من مركبة بنفس الرقم من بلدان مختلفة
        public const string SelectOpenByPlateSql = SelectColumns + "WHERE t.PlateNumber = @plate AND t.ExitTime IS NULL ORDER BY t.EntryTime";

        public const string SelectInsideSql = SelectColumns + "WHERE t.ExitTime IS NULL ORDER BY t.EntryTime DESC";

        public const string CountInsideSql = "SELECT COUNT(*) FROM dbo.Tickets WHERE ExitTime IS NULL";

        public const string InsertSql =
            @"INSERT INTO dbo.Tickets (PlateNumber, VehicleType, PlateCountry, PlateCountryName, EntryTime, EntryUserId, EntryShiftId)
              OUTPUT INSERTED.Id
              VALUES (@plate, @type, @country, @countryName, @entry, @userId, @shiftId)";

        public const string CompleteExitSql =
            @"UPDATE dbo.Tickets
              SET ExitTime = @exit, Subtotal = @amount, VatAmount = 0, Amount = @amount,
                  PaymentMethod = @method, IsLostTicket = @lost, ExitUserId = @userId, ExitShiftId = @shiftId
              WHERE Id = @id AND ExitTime IS NULL";

        public Ticket GetById(int id)
        {
            return Db.QuerySingle(SelectByIdSql, Map, Db.P("@id", id));
        }

        /// <summary>كل المركبات داخل الموقف بهذا الرقم (عادة واحدة، وقد تكون أكثر من بلد).</summary>
        public List<Ticket> GetOpenByPlate(string plate)
        {
            return Db.Query(SelectOpenByPlateSql, Map, Db.P("@plate", plate));
        }

        public List<Ticket> GetInside()
        {
            return Db.Query(SelectInsideSql, Map);
        }

        public int CountInside()
        {
            return Db.ScalarInt(CountInsideSql);
        }

        public int Insert(string plate, string vehicleType, string country, string countryName,
                          DateTime entry, int userId, int? shiftId)
        {
            return Convert.ToInt32(Db.Scalar(InsertSql,
                Db.P("@plate", plate),
                Db.P("@type", vehicleType),
                Db.P("@country", PlateCountries.Normalize(country)),
                Db.P("@countryName", string.IsNullOrWhiteSpace(countryName) ? null : countryName),
                Db.P("@entry", entry),
                Db.P("@userId", userId),
                Db.P("@shiftId", shiftId)));
        }

        /// <summary>يسجل الخروج. يرجع false إذا كانت التذكرة مغلقة مسبقًا (مثلًا من بوابة أخرى).</summary>
        public bool CompleteExit(int ticketId, DateTime exit, decimal amount,
                                 string paymentMethod, bool lost, int userId, int? shiftId)
        {
            int rows = Db.Execute(CompleteExitSql,
                Db.P("@exit", exit),
                Db.P("@amount", amount),
                Db.P("@method", paymentMethod),
                Db.P("@lost", lost),
                Db.P("@userId", userId),
                Db.P("@shiftId", shiftId),
                Db.P("@id", ticketId));
            return rows == 1;
        }

        private static Ticket Map(SqlDataReader r)
        {
            return new Ticket
            {
                Id = Db.GetInt(r, "Id"),
                PlateNumber = Db.GetString(r, "PlateNumber"),
                VehicleType = Db.GetString(r, "VehicleType"),
                PlateCountry = PlateCountries.Normalize(Db.GetString(r, "PlateCountry")),
                PlateCountryName = Db.GetString(r, "PlateCountryName"),
                EntryTime = Db.GetDateTime(r, "EntryTime"),
                ExitTime = Db.GetNullableDateTime(r, "ExitTime"),
                Amount = Db.GetNullableDecimal(r, "Amount"),
                PaymentMethod = Db.GetString(r, "PaymentMethod"),
                IsLostTicket = Db.GetBool(r, "IsLostTicket"),
                EntryUserId = Db.GetInt(r, "EntryUserId"),
                ExitUserId = Db.GetNullableInt(r, "ExitUserId"),
                EntryUserName = Db.GetString(r, "EntryUserName"),
                ExitUserName = Db.GetString(r, "ExitUserName")
            };
        }
    }

    /// <summary>جدول المصروفات.</summary>
    public class ExpenseRepository
    {
        public const string InsertSql =
            @"INSERT INTO dbo.Expenses (Description, Amount, ExpenseDate, UserId, ShiftId)
              OUTPUT INSERTED.Id
              VALUES (@description, @amount, @date, @userId, @shiftId)";

        public int Add(Expense expense)
        {
            return Convert.ToInt32(Db.Scalar(InsertSql,
                Db.P("@description", expense.Description),
                Db.P("@amount", expense.Amount),
                Db.P("@date", expense.ExpenseDate),
                Db.P("@userId", expense.UserId),
                Db.P("@shiftId", expense.ShiftId)));
        }
    }

    /// <summary>جدول الاشتراكات الشهرية.</summary>
    public class SubscriptionRepository
    {
        private const string SelectColumns =
            @"SELECT Id, PlateNumber, CustomerName, Phone, StartDate, EndDate, Amount,
                     PaymentMethod, CreatedAt, UserId, ShiftId, SubscriptionType, SpotNumber, Notes
              FROM dbo.Subscriptions ";

        public const string SelectAllSql = SelectColumns + "ORDER BY EndDate DESC, Id DESC";

        public const string SelectActiveByPlateSql =
            SelectColumns + "WHERE PlateNumber = @plate AND StartDate <= @day AND EndDate >= @day ORDER BY EndDate DESC";

        public const string InsertSql =
            @"INSERT INTO dbo.Subscriptions
                  (PlateNumber, CustomerName, Phone, StartDate, EndDate, Subtotal, VatAmount, Amount, PaymentMethod,
                   UserId, ShiftId, SubscriptionType, SpotNumber, Notes)
              OUTPUT INSERTED.Id
              VALUES (@plate, @name, @phone, @start, @end, @amount, 0, @amount, @method,
                      @userId, @shiftId, @type, @spot, @notes)";

        /// <summary>
        /// عدد المواقف المؤجَّرة السارية التي سيارتها غير موجودة الآن (الموقف محجوز وفاضي).
        /// تُخصم من المواقف المتاحة حتى لا يأخذها زائر عادي.
        /// </summary>
        public const string CountReservedEmptyRentalsSql =
            @"SELECT COUNT(DISTINCT s.PlateNumber)
              FROM dbo.Subscriptions s
              WHERE s.SubscriptionType = N'Rental' AND s.StartDate <= @day AND s.EndDate >= @day
                AND NOT EXISTS (SELECT 1 FROM dbo.Tickets t WHERE t.PlateNumber = s.PlateNumber AND t.ExitTime IS NULL)";

        public List<Subscription> GetAll()
        {
            return Db.Query(SelectAllSql, Map);
        }

        public Subscription GetActive(string plate, DateTime day)
        {
            return Db.QuerySingle(SelectActiveByPlateSql, Map, Db.P("@plate", plate), Db.P("@day", day.Date));
        }

        public int Add(Subscription s)
        {
            return Convert.ToInt32(Db.Scalar(InsertSql,
                Db.P("@plate", s.PlateNumber),
                Db.P("@name", s.CustomerName),
                Db.P("@phone", s.Phone),
                Db.P("@start", s.StartDate.Date),
                Db.P("@end", s.EndDate.Date),
                Db.P("@amount", s.Amount),
                Db.P("@method", s.PaymentMethod),
                Db.P("@userId", s.UserId),
                Db.P("@shiftId", s.ShiftId),
                Db.P("@type", s.SubscriptionType ?? SubscriptionTypes.Monthly),
                Db.P("@spot", string.IsNullOrWhiteSpace(s.SpotNumber) ? null : s.SpotNumber),
                Db.P("@notes", string.IsNullOrWhiteSpace(s.Notes) ? null : s.Notes)));
        }

        public int CountReservedEmptyRentals(DateTime day)
        {
            return Db.ScalarInt(CountReservedEmptyRentalsSql, Db.P("@day", day.Date));
        }

        private static Subscription Map(SqlDataReader r)
        {
            return new Subscription
            {
                Id = Db.GetInt(r, "Id"),
                PlateNumber = Db.GetString(r, "PlateNumber"),
                CustomerName = Db.GetString(r, "CustomerName"),
                Phone = Db.GetString(r, "Phone"),
                StartDate = Db.GetDateTime(r, "StartDate"),
                EndDate = Db.GetDateTime(r, "EndDate"),
                Amount = Db.GetDecimal(r, "Amount"),
                PaymentMethod = Db.GetString(r, "PaymentMethod"),
                CreatedAt = Db.GetDateTime(r, "CreatedAt"),
                UserId = Db.GetInt(r, "UserId"),
                ShiftId = Db.GetNullableInt(r, "ShiftId"),
                SubscriptionType = Db.GetString(r, "SubscriptionType") ?? SubscriptionTypes.Monthly,
                SpotNumber = Db.GetString(r, "SpotNumber"),
                Notes = Db.GetString(r, "Notes")
            };
        }
    }
}
