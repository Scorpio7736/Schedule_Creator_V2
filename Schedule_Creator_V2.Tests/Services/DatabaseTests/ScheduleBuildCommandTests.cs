using System;
using System.Transactions;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.Services.Database;
using Schedule_Creator_V2.Services.Scheduling;
using Xunit;
using DatabaseBase = Schedule_Creator_V2.Services.Database.Database;

namespace Schedule_Creator_V2.Tests.Services.Database;

public sealed class ScheduleBuildCommandTests : IClassFixture<DatabaseCreateTestFixture>
{
    [Fact]
    public void GeneratesFromTheConfiguredDatabaseAndSavesOnlyWhenRequested()
    {
        using var rollback = new TransactionScope();
        string email = $"{Guid.NewGuid():N}@example.com";
        DatabaseCreate.CreateStaff("Schedule", "", "Test", Positions.Attendant, null, email, true);
        int id = DatabaseBase.ExecuteScalar<int>(
            "SELECT id FROM [UWGB].[Staff] WHERE email = @email;", new SqlParameter("@email", email));
        var start = new TimeOnly(14, 0);
        var end = new TimeOnly(17, 0);
        DatabaseJobHours.Save([new JobSettings(DayOfWeek.Sunday, start, end)], [], replaceAll: true);
        Assert.True(DatabaseAvailability.Save(id, clearExisting: false, [new Availability(id, DayOfWeek.Sunday, start, end)]));
        string name = $"Build-{Guid.NewGuid():N}";
        AutoGenShiftTemplate[] templates = [new(start, end, AutoGenShiftType.AnyStaff)];

        var candidates = DatabaseRead.ReadAutoGenScheduleData();
        Assert.Contains(candidates, row => row.id == id && row.dayOfWeek == DayOfWeek.Sunday);
        var otherIds = candidates.Select(row => row.id).Where(candidate => candidate != id).Distinct().ToArray();
        var excluded = ScheduleGeneratorService.GenerateDraft(name, templates, [.. otherIds, id]);
        Assert.Null(Assert.Single(excluded).staffID);
        var shifts = ScheduleGeneratorService.GenerateDraft(name, templates, otherIds);
        var shift = Assert.Single(shifts);
        Assert.Equal(DayOfWeek.Sunday, shift.dayOfWeek);
        Assert.Equal(id, shift.staffID);
        Assert.Empty(ScheduleService.GetSchedule(name));

        ScheduleService.SaveSchedule(shifts);
        Assert.Equal(shift, Assert.Single(ScheduleService.GetSchedule(name)));
        Assert.Throws<InvalidOperationException>(() => ScheduleService.SaveSchedule(shifts));
    }
}
