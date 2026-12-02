using System;
using System.Transactions;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Services.Database;
using Xunit;
using DatabaseBase = Schedule_Creator_V2.Services.Database.Database;

namespace Schedule_Creator_V2.Tests.Services.Database;

public sealed class SaveDaysOffTests : IClassFixture<DatabaseCreateTestFixture>
{
    [Fact]
    public void Save_ReplacesOverlappingDaysAndKeepsOtherDates()
    {
        using var rollback = new TransactionScope();
        string email = $"{Guid.NewGuid():N}@example.com";
        DatabaseCreate.CreateStaff("Time", "", "Off", Positions.Attendant, null, email, false);
        int id = DatabaseBase.ExecuteScalar<int>(
            "SELECT id FROM [UWGB].[Staff] WHERE email = @email;", new SqlParameter("@email", email));
        var first = new DateOnly(2026, 12, 18);
        var second = first.AddDays(1);
        var third = first.AddDays(2);

        Assert.True(DatabaseDaysOff.Save(id, first, second, "Original"));
        Assert.True(DatabaseDaysOff.Save(id, second, third, "Updated"));

        using var reader = DatabaseBase.ExecuteReader(
            "SELECT [Date], reason FROM [UWGB].[DaysOff] WHERE id = @id ORDER BY [Date];",
            new SqlParameter("@id", id));

        Assert.True(reader.Read());
        Assert.Equal(first, DateOnly.FromDateTime(reader.GetDateTime(0)));
        Assert.Equal("Original", reader.GetString(1));
        foreach (var date in new[] { second, third })
        {
            Assert.True(reader.Read());
            Assert.Equal(date, DateOnly.FromDateTime(reader.GetDateTime(0)));
            Assert.Equal("Updated", reader.GetString(1));
        }

        Assert.False(reader.Read());
        reader.Close();

        Assert.Equal(3, DatabaseDaysOff.Read(id, null).Count);
        Assert.Contains(DatabaseDaysOff.Read(null, first),
            row => row.fName == "Time" && row.lName == "Off" && row.date == first && row.reason == "Original");
        Assert.Equal("Updated", Assert.Single(DatabaseDaysOff.Read(id, second)).reason);

        Assert.Equal(2, DatabaseDaysOff.Remove(id, second, third));
        Assert.Equal(0, DatabaseDaysOff.Remove(id, second, third));
        Assert.Equal(1, DatabaseBase.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM [UWGB].[DaysOff] WHERE id = @id AND [Date] = @date;",
            new SqlParameter("@id", id), new SqlParameter("@date", first)));
    }
}
