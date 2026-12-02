using System;
using System.Transactions;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Services.Database;
using Xunit;

namespace Schedule_Creator_V2.Tests.Services.Database;

public sealed class StaffAvailabilityCommandTests : IClassFixture<DatabaseCreateTestFixture>
{
    [Fact]
    public void ReplacesAppendsAndResetsRangesForOnlyTheSelectedStaff()
    {
        using var rollback = new TransactionScope();
        int firstId = InsertStaff();
        int secondId = InsertStaff();
        var monday = new Availability(firstId, DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(12, 0));
        var friday = new Availability(firstId, DayOfWeek.Friday, new TimeOnly(10, 0), new TimeOnly(14, 0));
        var otherRange = monday with { id = secondId };

        Assert.True(DatabaseAvailability.Save(firstId, clearExisting: false, [monday]));
        Assert.True(DatabaseAvailability.Save(secondId, clearExisting: false, [otherRange]));

        Assert.True(DatabaseAvailability.Save(firstId, clearExisting: true, [friday]));
        Assert.Equal(friday, Assert.Single(DatabaseRead.ReadAvailByID(firstId)));

        Assert.True(DatabaseAvailability.Save(firstId, clearExisting: false, [monday]));
        Assert.Equal(2, DatabaseRead.ReadAvailByID(firstId).Count);

        Assert.True(DatabaseAvailability.Save(firstId, clearExisting: true, []));
        Assert.Empty(DatabaseRead.ReadAvailByID(firstId));
        Assert.Equal(otherRange, Assert.Single(DatabaseRead.ReadAvailByID(secondId)));
    }

    private static int InsertStaff()
    {
        string email = $"{Guid.NewGuid():N}@example.com";
        DatabaseCreate.CreateStaff("Availability", "", "Test", Positions.Attendant, null, email, false);
        return Schedule_Creator_V2.Services.Database.Database.ExecuteScalar<int>(
            "SELECT id FROM [UWGB].[Staff] WHERE email = @email;", new SqlParameter("@email", email));
    }
}
