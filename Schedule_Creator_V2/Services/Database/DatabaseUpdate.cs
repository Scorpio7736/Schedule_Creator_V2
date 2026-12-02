using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models.Enums;
using System.Data;

namespace Schedule_Creator_V2.Services.Database
{
    internal class DatabaseUpdate : Database
    {

        public static void UpdateStaff(int id, string fName, string mName, string lName, Positions position, string studentEmail)
        {
            UpdateStaffFields(id, fName, mName, lName, position, studentEmail);
        }

        internal static bool UpdateStaffFields(int id, string? firstName, string? middleName, string? lastName,
            Positions? position, string? email)
        {
            return ExecuteNonQuery(
                Queries.UpdateStaff,
                new SqlParameter("@id", id),
                StaffField("@fName", firstName),
                StaffField("@mName", middleName),
                StaffField("@lName", lastName),
                StaffField("@position", position?.ToString()),
                StaffField("@email", email)) > 0;
        }

        private static SqlParameter StaffField(string name, string? value) =>
            new(name, SqlDbType.NVarChar) { Value = (object?)value ?? DBNull.Value };

        public static bool UpdateBelayCert(int id, bool isBelayCertified, DateOnly? certifiedOn = null, DateOnly? expiresOn = null)
        {
            return ExecuteNonQuery(
                Queries.UpdateBelayCert,
                new SqlParameter("@id", id),
                new SqlParameter("@belayCert", isBelayCertified.ToString()),
                new SqlParameter(
                    "@certifiedOn",
                    certifiedOn.HasValue ? (object)certifiedOn.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value
                    ),
                new SqlParameter(
                    "@expiresOn",
                    expiresOn.HasValue ? (object)expiresOn.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value
                    )) > 0;
        }

    }
}
