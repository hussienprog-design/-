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
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Tickets
                   WHERE ExitTime >= @from AND ExitTime < @to AND PaymentMethod = N'Cash')
                + (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Subscriptions
                   WHERE CreatedAt >= @from AND CreatedAt < @to AND PaymentMethod = N'Cash') AS CashIncome,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Tickets
                   WHERE ExitTime >= @from AND ExitTime < @to AND PaymentMethod = N'Card')
                + (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Subscriptions
                   WHERE CreatedAt >= @from AND CreatedAt < @to AND PaymentMethod = N'Card') AS CardIncome,
                (SELECT COUNT(*) FROM dbo.Tickets
                   WHERE ExitTime >= @from AND ExitTime < @to AND PaymentMethod <> N'Cancelled'
                     AND PlateCountry <> N'YE') AS ForeignCount,
                (SELECT ISNULL(SUM(Amount), 0) FROM dbo.Tickets
                   WHERE ExitTime >= @from AND ExitTime < @to AND PaymentMethod IN (N'Cash', N'Card')
                     AND PlateCountry <> N'YE') AS ForeignIncome";

        public const string MovementsSql =
            @"SELECT t.ExitTime AS MoveTime, N'إيراد' AS Kind,
                     N'تذكرة #' + CAST(t.Id AS NVARCHAR(10)) + N' - ' + t.PlateNumber
                     + CASE t.PlateCountry WHEN N'SA' THEN N' (سعودية)' WHEN N'OM' THEN N' (عمانية)'
                                           WHEN N'XX' THEN N' (' + ISNULL(NULLIF(t.PlateCountryName, N''), N'أخرى') + N')'
                                           ELSE N'' END AS Description,
                     t.PaymentMethod, t.Amount AS Amount, u.FullName AS UserName
              FROM dbo.Tickets t
              LEFT JOIN dbo.Users u ON u.Id = t.ExitUserId
              WHERE t.ExitTime >= @from AND t.ExitTime < @to AND t.PaymentMethod IN (N'Cash', N'Card')

              UNION ALL

              SELECT s.CreatedAt, N'إيراد',
                     CASE s.SubscriptionType WHEN N'Rental' THEN N'إيجار موقف - ' WHEN N'Permit' THEN N'تصريح - ' ELSE N'اشتراك - ' END
                     + s.CustomerName + N' - ' + s.PlateNumber,
                     s.PaymentMethod, s.Amount, u.FullName
              FROM dbo.Subscriptions s
              LEFT JOIN dbo.Users u ON u.Id = s.UserId
              WHERE s.CreatedAt >= @from AND s.CreatedAt < @to AND s.Amount > 0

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
                CashIncome = Db.GetDecimal(r, "CashIncome"),
                CardIncome = Db.GetDecimal(r, "CardIncome"),
                ForeignCount = Db.GetInt(r, "ForeignCount"),
                ForeignIncome = Db.GetDecimal(r, "ForeignIncome")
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

        public const string RecentBackupsSql =
            @"SELECT TOP 30 b.backup_finish_date AS FinishedAt, m.physical_device_name AS FilePath
              FROM msdb.dbo.backupset b
              INNER JOIN msdb.dbo.backupmediafamily m ON m.media_set_id = b.media_set_id
              WHERE b.database_name = @db AND b.type = 'D'
              ORDER BY b.backup_finish_date DESC";

        /// <summary>آخر النسخ الاحتياطية المسجلة في SQL Server لهذه القاعدة (التاريخ + مسار الملف).</summary>
        public List<KeyValuePair<DateTime, string>> GetRecentBackups()
        {
            string dbName = new SqlConnectionStringBuilder(Db.ConnectionString).InitialCatalog;
            return Db.Query(RecentBackupsSql, r => new KeyValuePair<DateTime, string>(
                Db.GetDateTime(r, "FinishedAt"), Db.GetString(r, "FilePath")), Db.P("@db", dbName));
        }

        public const string DefaultBackupFolderSql = "SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(4000))";

        /// <summary>
        /// مجلد النسخ الافتراضي لـ SQL Server. خدمة SQL Server تملك صلاحية الكتابة فيه دائمًا،
        /// بعكس مجلدات المستخدم مثل "المستندات".
        /// </summary>
        public string GetDefaultBackupFolder()
        {
            object value = Db.Scalar(DefaultBackupFolderSql);
            return value == null ? "" : value.ToString();
        }

        /// <summary>
        /// ينشئ ملف نسخة احتياطية ويرجع مسار الملف.
        /// إذا لم يُحدد مجلد، تُحفظ في مجلد النسخ الافتراضي لـ SQL Server.
        /// </summary>
        public string Backup(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) folder = GetDefaultBackupFolder();
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("اختر مجلد النسخ الاحتياطي أولًا.");

            try { Directory.CreateDirectory(folder); }
            catch { /* قد يكون المجلد على جهاز السيرفر، وSQL Server هو من يكتب فيه */ }

            string dbName = new SqlConnectionStringBuilder(Db.ConnectionString).InitialCatalog;
            string path = Path.Combine(folder, dbName + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bak");
            try
            {
                Db.Execute(BackupSql, Db.P("@db", dbName), Db.P("@path", path));
            }
            catch (SqlException ex)
            {
                // 3201 = لا يمكن فتح الملف: غالبًا خدمة SQL Server لا تملك صلاحية الكتابة على المجلد
                if (ex.Number == 3201)
                    throw new InvalidOperationException(
                        "خدمة SQL Server لا تستطيع الكتابة في هذا المجلد.\n" +
                        "اترك خانة المجلد فارغة لاستخدام المجلد الافتراضي، أو اختر مجلدًا مثل C:\\ParkingBackups " +
                        "وامنح المستخدم \"NT SERVICE\\MSSQLSERVER\" صلاحية الكتابة عليه.", ex);
                throw;
            }
            return path;
        }

        /// <summary>
        /// يستعيد قاعدة البيانات من ملف .bak (يستبدل كل البيانات الحالية).
        /// يتصل بقاعدة master لأن القاعدة المستعادة يجب ألا تكون مستخدمة.
        /// </summary>
        public void Restore(string backupFile)
        {
            // ملاحظة: لا نستخدم File.Exists هنا، لأن ملفات النسخ غالبًا في مجلد لا يقرؤه إلا SQL Server.
            // SQL Server نفسه هو من يقرأ الملف، وإذا لم يجده يرجع خطأ واضح (نترجمه بالأسفل).
            if (string.IsNullOrWhiteSpace(backupFile)) throw new ArgumentException("اختر ملف النسخة.");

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
                catch (SqlException ex)
                {
                    if (ex.Number == 3201)
                        throw new InvalidOperationException("SQL Server لم يستطع فتح ملف النسخة. تأكد أن الملف موجود وأن خدمة SQL Server تستطيع قراءته.", ex);
                    throw;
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
