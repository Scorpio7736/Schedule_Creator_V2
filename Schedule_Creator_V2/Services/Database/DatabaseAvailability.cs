using System.Data;
using System.Transactions;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models;

namespace Schedule_Creator_V2.Services.Database;

internal sealed class DatabaseAvailability : Database
{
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
