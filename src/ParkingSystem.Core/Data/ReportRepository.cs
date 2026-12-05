using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using ParkingSystem.Core.Models;

namespace ParkingSystem.Core.Data
{
    /// <summary>
    /// تقارير المحاسبة: ملخص الوردية، ملخص فترة، وحركة الصندوق.
    /// الفترات دائمًا [من, إلى) أي أن "إلى" غير مشمولة.
    /// </summary>
    public class ReportRepository
    {
        public const string ShiftSummarySql =
            @"SELECT
                (SELECT COUNT(*) FROM dbo.Tickets
                   WHERE ExitShiftId = @shiftId AND PaymentMethod <> N'Cancelled') AS TicketsCount,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Tickets
                   WHERE ExitShiftId = @shiftId AND PaymentMethod = N'Cash')
                + (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Subscriptions
                   WHERE ShiftId = @shiftId AND PaymentMethod = N'Cash') AS CashIncome,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Tickets
                   WHERE ExitShiftId = @shiftId AND PaymentMethod = N'Card')
                + (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Subscriptions
                   WHERE ShiftId = @shiftId AND PaymentMethod = N'Card') AS CardIncome,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Expenses
                   WHERE ShiftId = @shiftId) AS CashExpenses";

        public const string PeriodSummarySql =
            @"SELECT
                (SELECT COUNT(*) FROM dbo.Tickets
                   WHERE ExitTime >= @from AND ExitTime < @to AND PaymentMethod <> N'Cancelled') AS TicketsCount,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Tickets
                   WHERE ExitTime >= @from AND ExitTime < @to AND PaymentMethod IN (N'Cash', N'Card')) AS TicketsIncome,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Subscriptions
                   WHERE CreatedAt >= @from AND CreatedAt < @to) AS SubscriptionsIncome,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Expenses
                   WHERE ExpenseDate >= @from AND ExpenseDate < @to) AS Expenses,
                (SELECT ISNULL(SUM(VatAmount), 0) FROM dbo.Tickets
                   WHERE ExitTime >= @from AND ExitTime < @to AND PaymentMethod IN (N'Cash', N'Card'))
                + (SELECT ISNULL(SUM(VatAmount), 0) FROM dbo.Subscriptions
                   WHERE CreatedAt >= @from AND CreatedAt < @to) AS VatTotal,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Tickets
                   WHERE ExitTime >= @from AND ExitTime < @to AND PaymentMethod = N'Cash')
                + (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Subscriptions
                   WHERE CreatedAt >= @from AND CreatedAt < @to AND PaymentMethod = N'Cash') AS CashIncome,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Tickets
                   WHERE ExitTime >= @from AND ExitTime < @to AND PaymentMethod = N'Card')
                + (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Subscriptions
                   WHERE CreatedAt >= @from AND CreatedAt < @to AND PaymentMethod = N'Card') AS CardIncome";

        public const string MovementsSql =
            @"SELECT t.ExitTime AS MoveTime, N'إيراد' AS Kind,
                     N'تذكرة #' + CAST(t.Id AS NVARCHAR(10)) + N' - ' + t.PlateNumber AS Description,
                     t.PaymentMethod, t.Amount AS Amount, u.FullName AS UserName
              FROM dbo.Tickets t
              LEFT JOIN dbo.Users u ON u.Id = t.ExitUserId
              WHERE t.ExitTime >= @from AND t.ExitTime < @to AND t.PaymentMethod IN (N'Cash', N'Card')

              UNION ALL

              SELECT s.CreatedAt, N'إيراد',
                     N'اشتراك - ' + s.CustomerName + N' - ' + s.PlateNumber,
                     s.PaymentMethod, s.Amount, u.FullName
              FROM dbo.Subscriptions s
              LEFT JOIN dbo.Users u ON u.Id = s.UserId
              WHERE s.CreatedAt >= @from AND s.CreatedAt < @to

              UNION ALL

              SELECT e.ExpenseDate, N'مصروف', e.Description, N'Cash', -e.Amount, u.FullName
              FROM dbo.Expenses e
              LEFT JOIN dbo.Users u ON u.Id = e.UserId
              WHERE e.ExpenseDate >= @from AND e.ExpenseDate < @to

              ORDER BY MoveTime DESC";

        public ShiftSummary GetShiftSummary(Shift shift)
        {
            var summary = Db.QuerySingle(ShiftSummarySql, r => new ShiftSummary
            {
                TicketsCount = Db.GetInt(r, "TicketsCount"),
                CashIncome = Db.GetDecimal(r, "CashIncome"),
                CardIncome = Db.GetDecimal(r, "CardIncome"),
                CashExpenses = Db.GetDecimal(r, "CashExpenses")
            }, Db.P("@shiftId", shift.Id));

            summary.Shift = shift;
            return summary;
        }

        public PeriodSummary GetPeriodSummary(DateTime from, DateTime to)
        {
            var summary = Db.QuerySingle(PeriodSummarySql, r => new PeriodSummary
            {
                TicketsCount = Db.GetInt(r, "TicketsCount"),
                TicketsIncome = Db.GetDecimal(r, "TicketsIncome"),
                SubscriptionsIncome = Db.GetDecimal(r, "SubscriptionsIncome"),
                Expenses = Db.GetDecimal(r, "Expenses"),
                VatTotal = Db.GetDecimal(r, "VatTotal"),
                CashIncome = Db.GetDecimal(r, "CashIncome"),
                CardIncome = Db.GetDecimal(r, "CardIncome")
            }, Db.P("@from", from), Db.P("@to", to));

            summary.From = from;
            summary.To = to;
            return summary;
        }

        public List<CashMovement> GetMovements(DateTime from, DateTime to)
        {
            return Db.Query(MovementsSql, r => new CashMovement
            {
                Time = Db.GetDateTime(r, "MoveTime"),
                Kind = Db.GetString(r, "Kind"),
                Description = Db.GetString(r, "Description"),
                PaymentMethod = Db.GetString(r, "PaymentMethod"),
                Amount = Db.GetDecimal(r, "Amount"),
                UserName = Db.GetString(r, "UserName")
            }, Db.P("@from", from), Db.P("@to", to));
        }
    }

    /// <summary>النسخ الاحتياطي والاستعادة لقاعدة البيانات.</summary>
    public class BackupRepository
    {
        public const string BackupSql = "BACKUP DATABASE @db TO DISK = @path WITH INIT, NAME = N'ParkingSystem Backup'";

        /// <summary>ينشئ ملف نسخة احتياطية في المجلد المحدد ويرجع مسار الملف.</summary>
        public string Backup(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("اختر مجلد النسخ الاحتياطي أولًا.");
            Directory.CreateDirectory(folder);

            string dbName = new SqlConnectionStringBuilder(Db.ConnectionString).InitialCatalog;
            string path = Path.Combine(folder, dbName + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bak");
            Db.Execute(BackupSql, Db.P("@db", dbName), Db.P("@path", path));
            return path;
        }

        /// <summary>
        /// يستعيد قاعدة البيانات من ملف .bak (يستبدل كل البيانات الحالية).
        /// يتصل بقاعدة master لأن القاعدة المستعادة يجب ألا تكون مستخدمة.
        /// </summary>
        public void Restore(string backupFile)
        {
            if (!File.Exists(backupFile)) throw new FileNotFoundException("ملف النسخة غير موجود.", backupFile);

            var builder = new SqlConnectionStringBuilder(Db.ConnectionString);
            string dbName = builder.InitialCatalog;
            if (!Regex.IsMatch(dbName, "^[A-Za-z0-9_]+$"))
                throw new InvalidOperationException("اسم قاعدة البيانات غير صالح.");

            builder.InitialCatalog = "master";
            SqlConnection.ClearAllPools();

            using (var connection = new SqlConnection(builder.ConnectionString))
            {
                connection.Open();
                string singleUser = "ALTER DATABASE [" + dbName + "] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;";
                string restore = "RESTORE DATABASE [" + dbName + "] FROM DISK = @path WITH REPLACE;";
                string multiUser = "ALTER DATABASE [" + dbName + "] SET MULTI_USER;";

                ExecuteOn(connection, singleUser, null);
                try
                {
                    ExecuteOn(connection, restore, Db.P("@path", backupFile));
                }
                finally
                {
                    // نرجع القاعدة لوضعها الطبيعي حتى لو فشلت الاستعادة
                    ExecuteOn(connection, multiUser, null);
                }
            }
        }

        private static void ExecuteOn(SqlConnection connection, string sql, SqlParameter parameter)
        {
            using (var command = Db.CreateCommand(connection, null, sql, new[] { parameter }))
            {
                command.CommandTimeout = 300;
                command.ExecuteNonQuery();
            }
        }
    }
}
