using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace ParkingSystem.Core.Data
{
    /// <summary>
    /// مساعد بسيط للتعامل مع SQL Server باستخدام ADO.NET مباشرة (بدون مكتبات معقدة).
    ///
    /// مثال:
    ///   int count = Db.ScalarInt("SELECT COUNT(*) FROM Tickets WHERE ExitTime IS NULL");
    ///   Db.Execute("DELETE FROM Expenses WHERE Id = @id", Db.P("@id", 5));
    ///
    /// كل القيم تُمرَّر كـ Parameters وليس بدمج النصوص، وهذا يحمي من هجمات SQL Injection.
    /// </summary>
    public static class Db
    {
        /// <summary>نص الاتصال بقاعدة البيانات، يُضبط مرة واحدة عند تشغيل البرنامج.</summary>
        public static string ConnectionString { get; set; }

        public const string DefaultConnectionString =
            @"Server=(localdb)\MSSQLLocalDB;Database=ParkingDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=60";

        /// <summary>ينشئ Parameter. القيمة null تتحول تلقائيًا إلى DBNull.</summary>
        public static SqlParameter P(string name, object value)
        {
            return new SqlParameter(name, value ?? DBNull.Value);
        }

        public static SqlConnection OpenConnection()
        {
            if (string.IsNullOrWhiteSpace(ConnectionString))
                throw new InvalidOperationException("لم يتم ضبط نص الاتصال بقاعدة البيانات.");

            var connection = new SqlConnection(ConnectionString);
            connection.Open();
            return connection;
        }

        /// <summary>تنفيذ INSERT / UPDATE / DELETE. يرجع عدد الصفوف المتأثرة.</summary>
        public static int Execute(string sql, params SqlParameter[] parameters)
        {
            using (var connection = OpenConnection())
            using (var command = CreateCommand(connection, null, sql, parameters))
            {
                return command.ExecuteNonQuery();
            }
        }

        /// <summary>يرجع أول قيمة من أول صف (مثل COUNT أو SUM).</summary>
        public static object Scalar(string sql, params SqlParameter[] parameters)
        {
            using (var connection = OpenConnection())
            using (var command = CreateCommand(connection, null, sql, parameters))
            {
                object value = command.ExecuteScalar();
                return value == DBNull.Value ? null : value;
            }
        }

        public static int ScalarInt(string sql, params SqlParameter[] parameters)
        {
            object value = Scalar(sql, parameters);
            return value == null ? 0 : Convert.ToInt32(value);
        }

        public static decimal ScalarDecimal(string sql, params SqlParameter[] parameters)
        {
            object value = Scalar(sql, parameters);
            return value == null ? 0m : Convert.ToDecimal(value);
        }

        /// <summary>يقرأ صفوفًا ويحوّل كل صف إلى كائن باستخدام الدالة map.</summary>
        public static List<T> Query<T>(string sql, Func<SqlDataReader, T> map, params SqlParameter[] parameters)
        {
            var list = new List<T>();
            using (var connection = OpenConnection())
            using (var command = CreateCommand(connection, null, sql, parameters))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    list.Add(map(reader));
                }
            }
            return list;
        }

        /// <summary>يرجع أول صف فقط أو القيمة الافتراضية (null) إذا لم توجد نتائج.</summary>
        public static T QuerySingle<T>(string sql, Func<SqlDataReader, T> map, params SqlParameter[] parameters) where T : class
        {
            List<T> list = Query(sql, map, parameters);
            return list.Count > 0 ? list[0] : null;
        }

        /// <summary>يرجع النتائج في DataTable (مفيد لعرضها في DataGridView مباشرة).</summary>
        public static DataTable QueryTable(string sql, params SqlParameter[] parameters)
        {
            using (var connection = OpenConnection())
            using (var command = CreateCommand(connection, null, sql, parameters))
            using (var adapter = new SqlDataAdapter(command))
            {
                var table = new DataTable();
                adapter.Fill(table);
                return table;
            }
        }

        public static SqlCommand CreateCommand(SqlConnection connection, SqlTransaction transaction,
                                               string sql, SqlParameter[] parameters)
        {
            var command = new SqlCommand(sql, connection, transaction);
            command.CommandTimeout = 60;
            if (parameters != null)
            {
                foreach (SqlParameter p in parameters)
                {
                    if (p != null) command.Parameters.Add(p);
                }
            }
            return command;
        }

        // ---------- دوال مساعدة لقراءة الأعمدة مع التعامل مع NULL ----------

        public static string GetString(SqlDataReader r, string column)
        {
            object v = r[column];
            return v == DBNull.Value ? null : Convert.ToString(v);
        }

        public static int GetInt(SqlDataReader r, string column)
        {
            object v = r[column];
            return v == DBNull.Value ? 0 : Convert.ToInt32(v);
        }

        public static int? GetNullableInt(SqlDataReader r, string column)
        {
            object v = r[column];
            return v == DBNull.Value ? (int?)null : Convert.ToInt32(v);
        }

        public static decimal GetDecimal(SqlDataReader r, string column)
        {
            object v = r[column];
            return v == DBNull.Value ? 0m : Convert.ToDecimal(v);
        }

        public static decimal? GetNullableDecimal(SqlDataReader r, string column)
        {
            object v = r[column];
            return v == DBNull.Value ? (decimal?)null : Convert.ToDecimal(v);
        }

        public static DateTime GetDateTime(SqlDataReader r, string column)
        {
            return Convert.ToDateTime(r[column]);
        }

        public static DateTime? GetNullableDateTime(SqlDataReader r, string column)
        {
            object v = r[column];
            return v == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(v);
        }

        public static bool GetBool(SqlDataReader r, string column)
        {
            object v = r[column];
            return v != DBNull.Value && Convert.ToBoolean(v);
        }
    }
}
