using System.Data;
using Microsoft.Data.SqlClient;

namespace Schedule_Creator_V2.Services.Database;

internal sealed class DatabaseDaysOff : Database
{
    internal const int MaxReasonLength = 50;

    internal static bool Save(int staffId, DateOnly start, DateOnly end, string reason)
    {
        if (start > end || reason.Length > MaxReasonLength)
        {
            throw new ArgumentException("Provide an ordered date range and a reason of up to 50 characters.");
        }

        return ExecuteScalar<int>(
            """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;

            DECLARE @saved int = 0;
            IF EXISTS (SELECT 1 FROM [UWGB].[Staff] WITH (UPDLOCK, HOLDLOCK) WHERE id = @id)
            BEGIN
                DELETE FROM [UWGB].[DaysOff] WHERE id = @id AND [Date] BETWEEN @start AND @end;

                ;WITH RequestedDays AS (
                    SELECT @start AS [Date]
                    UNION ALL
                    SELECT DATEADD(day, 1, [Date]) FROM RequestedDays WHERE [Date] < @end
                )
                INSERT INTO [UWGB].[DaysOff] (id, [Date], reason)
                SELECT @id, [Date], @reason FROM RequestedDays OPTION (MAXRECURSION 0);
                SET @saved = 1;
            END;

            COMMIT TRANSACTION;
            SELECT @saved;
            """,
            new SqlParameter("@id", staffId),
            new SqlParameter("@start", SqlDbType.Date) { Value = start.ToDateTime(TimeOnly.MinValue) },
            new SqlParameter("@end", SqlDbType.Date) { Value = end.ToDateTime(TimeOnly.MinValue) },
            new SqlParameter("@reason", SqlDbType.NVarChar, MaxReasonLength) { Value = reason }) == 1;
    }
}
