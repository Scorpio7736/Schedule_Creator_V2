using System.Data;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models;

namespace Schedule_Creator_V2.Services.Database;

internal sealed class DatabaseDaysOff : Database
{
    internal const int MaxReasonLength = 50;

    internal static List<DaysOffLine> Read(int? staffId, DateOnly? date)
    {
        using var reader = ExecuteReader(
            """
            SELECT staff.fName, staff.lName, days.[Date], days.reason
            FROM [UWGB].[DaysOff] AS days
            INNER JOIN [UWGB].[Staff] AS staff ON staff.id = days.id
            WHERE (@id IS NULL OR days.id = @id) AND (@date IS NULL OR days.[Date] = @date)
            ORDER BY days.[Date], staff.lName, staff.fName, days.id, days.reason;
            """,
            new SqlParameter("@id", SqlDbType.Int) { Value = (object?)staffId ?? DBNull.Value },
            new SqlParameter("@date", SqlDbType.Date) { Value = (object?)date?.ToDateTime(TimeOnly.MinValue) ?? DBNull.Value });
        var rows = new List<DaysOffLine>();
        while (reader.Read())
        {
            rows.Add(new DaysOffLine(reader.GetString(0), reader.GetString(1),
                DateOnly.FromDateTime(reader.GetDateTime(2)), reader.GetString(3)));
        }

        return rows;
    }

    internal static int Remove(int staffId, DateOnly start, DateOnly end) => Write(staffId, start, end, null);

    internal static bool Save(int staffId, DateOnly start, DateOnly end, string reason)
    {
        return Write(staffId, start, end, reason) >= 0;
    }

    private static int Write(int staffId, DateOnly start, DateOnly end, string? reason)
    {
        if (start > end || reason?.Length > MaxReasonLength)
        {
            throw new ArgumentException("Provide an ordered date range and a reason of up to 50 characters.");
        }

        return ExecuteScalar<int>(
            """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;

            DECLARE @affected int = -1;
            IF EXISTS (SELECT 1 FROM [UWGB].[Staff] WITH (UPDLOCK, HOLDLOCK) WHERE id = @id)
            BEGIN
                DELETE FROM [UWGB].[DaysOff] WHERE id = @id AND [Date] BETWEEN @start AND @end;
                SET @affected = @@ROWCOUNT;

                IF @reason IS NOT NULL
                BEGIN
                    ;WITH RequestedDays AS (
                        SELECT @start AS [Date]
                        UNION ALL
                        SELECT DATEADD(day, 1, [Date]) FROM RequestedDays WHERE [Date] < @end
                    )
                    INSERT INTO [UWGB].[DaysOff] (id, [Date], reason)
                    SELECT @id, [Date], @reason FROM RequestedDays OPTION (MAXRECURSION 0);
                    SET @affected = @@ROWCOUNT;
                END;
            END;

            COMMIT TRANSACTION;
            SELECT @affected;
            """,
            new SqlParameter("@id", staffId),
            new SqlParameter("@start", SqlDbType.Date) { Value = start.ToDateTime(TimeOnly.MinValue) },
            new SqlParameter("@end", SqlDbType.Date) { Value = end.ToDateTime(TimeOnly.MinValue) },
            new SqlParameter("@reason", SqlDbType.NVarChar, MaxReasonLength) { Value = (object?)reason ?? DBNull.Value });
    }
}
