using Microsoft.Data.SqlClient;

namespace Schedule_Creator_V2.Services.Database
{
    internal class DatabaseDelete : Database
    {

        public static int DeleteScheduleByName(string scheduleName)
        {
            return ExecuteNonQuery(
                Queries.DeleteScheduleByName,
                new SqlParameter("@ScheduleName", scheduleName));
        }

        public static void DeleteDaysOff(int id, List<DateOnly> dates)
        {
            foreach (DateOnly date in dates)
            {
                ExecuteNonQuery(
                    Queries.DeleteDaysOff,
                    new SqlParameter("@id", id),
                    new SqlParameter("@date", date));
            }
        }

        public static void DeleteAllAvailability(int id)
        {
            ExecuteNonQuery(
                Queries.DeleteAllAvailability,
                new SqlParameter("@id", id)
                );
        }

        public static void DeleteJobSettingsOnDay(DayOfWeek dayOfWeek)
        {
            ExecuteNonQuery(
                Queries.DeleteJobSettingsOnDay,
                new SqlParameter("@DayOfWeek", dayOfWeek.ToString())
                );
        }

        public static void DeleteAllJobSettings()
        {
            ExecuteNonQuery(Queries.DeleteAllJobSettings);
        }

        public static bool DeleteAllByID(int id)
        {
            return ExecuteScalar<int>(
            """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;

            DECLARE @removed int = 0;
            IF EXISTS (SELECT 1 FROM [UWGB].[Staff] WITH (UPDLOCK, HOLDLOCK) WHERE id = @id)
            BEGIN
                UPDATE [UWGB].[Schedule] SET staffID = NULL WHERE staffID = @id;
                DELETE FROM [UWGB].[Availability] WHERE id = @id;
                DELETE FROM [UWGB].[DaysOff] WHERE id = @id;
                DELETE FROM [UWGB].[Staff] WHERE id = @id;
                SET @removed = @@ROWCOUNT;
            END;

            COMMIT TRANSACTION;
            SELECT @removed;
            """,
            new SqlParameter("@id", id)) == 1;
        }

    }
}
