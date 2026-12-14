using System.Data;
using System.Transactions;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models;

namespace Schedule_Creator_V2.Services.Database;

internal sealed class DatabaseAvailability : Database
{
    internal static bool RemoveRange(Availability range) =>
        ExecuteNonQuery(
            """
            DELETE TOP (1) FROM [UWGB].[Availability]
            WHERE id = @id AND dayOfTheWeek = @dayOfTheWeek
              AND startTime = @startTime AND endTime = @endTime;
            """,
            new SqlParameter("@id", SqlDbType.Int) { Value = range.id },
            new SqlParameter("@dayOfTheWeek", SqlDbType.Int) { Value = (int)range.dayOfTheWeek },
            new SqlParameter("@startTime", SqlDbType.Time) { Value = range.startTime.ToTimeSpan() },
            new SqlParameter("@endTime", SqlDbType.Time) { Value = range.endTime.ToTimeSpan() }) == 1;

    internal static bool Save(int staffId, bool clearExisting, IReadOnlyList<Availability> ranges)
    {
        using var transaction = new TransactionScope();
        using var connection = new SqlConnection(GetConnectionString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM [UWGB].[Staff] WITH (UPDLOCK, HOLDLOCK) WHERE id = @id;";
        command.Parameters.Add("@id", SqlDbType.Int).Value = staffId;

        if (command.ExecuteScalar() is null)
        {
            transaction.Complete();
            return false;
        }

        if (clearExisting)
        {
            command.CommandText = Queries.DeleteAllAvailability;
            command.ExecuteNonQuery();
        }

        command.CommandText = Queries.CreateAvailability;
        var day = command.Parameters.Add("@dayOfTheWeek", SqlDbType.Int);
        var start = command.Parameters.Add("@startTime", SqlDbType.Time);
        var end = command.Parameters.Add("@endTime", SqlDbType.Time);
        foreach (var range in ranges)
        {
            day.Value = (int)range.dayOfTheWeek;
            start.Value = range.startTime.ToTimeSpan();
            end.Value = range.endTime.ToTimeSpan();
            command.ExecuteNonQuery();
        }

        transaction.Complete();
        return true;
    }
}
