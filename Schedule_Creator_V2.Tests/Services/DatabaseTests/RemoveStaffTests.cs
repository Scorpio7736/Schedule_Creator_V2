extern alias DesktopApp;

using System.Transactions;
using Microsoft.Data.SqlClient;
using Xunit;
using DatabaseBase = Schedule_Creator_V2.Services.Database.Database;
using DatabaseDelete = DesktopApp::Schedule_Creator_V2.Services.Database.DatabaseDelete;

namespace Schedule_Creator_V2.Tests.Services.Database;

public sealed class RemoveStaffTests : IClassFixture<DatabaseCreateTestFixture>
{
    [Fact]
    public void RemoveStaff_ClearsStaffDataAndPreservesShiftAndJobSettings()
    {
        using var rollback = new TransactionScope();
        string schedule = $"RemoveStaff-{System.Guid.NewGuid():N}";
        string settingsKey = $"RemoveStaff-{System.Guid.NewGuid():N}";
        int id = DatabaseBase.ExecuteScalar<int>(
            """
            INSERT INTO [UWGB].[Staff] (fName, lName, position, email, belayCert)
            VALUES ('Test', 'Removal', 'Attendant', 'removal@example.com', 'False');
            DECLARE @staffId int = CONVERT(int, SCOPE_IDENTITY());
            INSERT INTO [UWGB].[Availability] (id, dayOfTheWeek, startTime, endTime)
            VALUES (@staffId, 1, '10:00', '12:00');
            INSERT INTO [UWGB].[DaysOff] (id, [Date], reason)
            VALUES (@staffId, '2026-12-15', 'Test');
            INSERT INTO [UWGB].[Schedule] (dayOfWeek, staffID, scheduleName, startTime, endTime)
            VALUES ('Monday', @staffId, @schedule, '10:00', '12:00');
            INSERT INTO [UWGB].[JobSettings] (DayOfWeek, OpeningTime, ClosingTime)
            VALUES (@settingsKey, '08:00', '18:00');
            SELECT @staffId;
            """, new SqlParameter("@schedule", schedule), new SqlParameter("@settingsKey", settingsKey));

        Assert.True(DatabaseDelete.DeleteAllByID(id));
        Assert.False(DatabaseDelete.DeleteAllByID(id));

        using var result = DatabaseBase.ExecuteReader(
            """
            SELECT
                (SELECT COUNT(*) FROM [UWGB].[Staff] WHERE id = @id),
                (SELECT COUNT(*) FROM [UWGB].[Availability] WHERE id = @id),
                (SELECT COUNT(*) FROM [UWGB].[DaysOff] WHERE id = @id),
                (SELECT COUNT(*) FROM [UWGB].[Schedule] WHERE scheduleName = @schedule AND staffID IS NULL),
                (SELECT COUNT(*) FROM [UWGB].[JobSettings]
                 WHERE DayOfWeek = @settingsKey AND OpeningTime = '08:00' AND ClosingTime = '18:00');
            """, new SqlParameter("@id", id), new SqlParameter("@schedule", schedule),
            new SqlParameter("@settingsKey", settingsKey));
        Assert.True(result.Read());
        Assert.Equal(0, result.GetInt32(0));
        Assert.Equal(0, result.GetInt32(1));
        Assert.Equal(0, result.GetInt32(2));
        Assert.Equal(1, result.GetInt32(3));
        Assert.Equal(1, result.GetInt32(4));
    }
}
