using System.Data;
using System.Transactions;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models;

namespace Schedule_Creator_V2.Services.Database;

internal sealed class DatabaseJobHours : Database
{
    internal static void Save(IReadOnlyList<JobSettings> hours, IReadOnlyList<DayOfWeek> daysToRemove, bool replaceAll)
    {
        using var transaction = new TransactionScope();
        using var connection = new SqlConnection(GetConnectionString());
        connection.Open();
        using var command = connection.CreateCommand();
        if (replaceAll)
        {
            command.CommandText = Queries.DeleteAllJobSettings;
            command.ExecuteNonQuery();
        }

        var day = command.Parameters.Add("@day", SqlDbType.NVarChar, 50);
        command.CommandText = "DELETE FROM [UWGB].[JobSettings] WHERE DayOfWeek = @day;";
        foreach (var dayToRemove in daysToRemove.Order())
        {
            day.Value = dayToRemove.ToString();
            command.ExecuteNonQuery();
        }

        var opening = command.Parameters.Add("@openingTime", SqlDbType.Time);
        var closing = command.Parameters.Add("@closingTime", SqlDbType.Time);
        string updateOrInsert = """
            UPDATE [UWGB].[JobSettings] WITH (UPDLOCK, HOLDLOCK)
            SET OpeningTime = @openingTime, ClosingTime = @closingTime WHERE DayOfWeek = @day;
            IF @@ROWCOUNT = 0
            """ + Environment.NewLine + Queries.CreateJobSettings;
        command.CommandText = replaceAll ? Queries.CreateJobSettings : updateOrInsert;
        foreach (var row in hours.OrderBy(row => row.dayOfWeek))
        {
            day.Value = row.dayOfWeek.ToString();
            opening.Value = row.openingTime.ToTimeSpan();
            closing.Value = row.closingTime.ToTimeSpan();
            command.ExecuteNonQuery();
        }

        transaction.Complete();
    }
}
