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
    public void EditsCopiesAndRenamesWithoutClobberingAStaleSchedule()
    {
        using var rollback = new TransactionScope();
        string name = $"Edit-{Guid.NewGuid():N}";
        string copy = $"Copy-{Guid.NewGuid():N}";
        string renamed = $"Renamed-{Guid.NewGuid():N}";
        var original = new ScheduleRow(DayOfWeek.Monday, null, new TimeOnly(14, 45), new TimeOnly(18, 15), name);
        var edited = original with { startTime = new TimeOnly(15, 0) };
        ScheduleService.SaveSchedule([original]);
        ScheduleService.ChangeSchedule("edit", name, name, [original], [edited], []);
        Assert.Equal(edited, Assert.Single(ScheduleService.GetSchedule(name)));

        ScheduleService.ChangeSchedule("copy", name, copy, [edited], [edited], []);
        Assert.Equal(edited with { scheduleName = copy }, Assert.Single(ScheduleService.GetSchedule(copy)));
        Assert.Equal(edited, Assert.Single(ScheduleService.GetSchedule(name)));

        ScheduleService.ChangeSchedule("rename", copy, renamed, [edited with { scheduleName = copy }], [], []);
        Assert.Empty(ScheduleService.GetSchedule(copy));
        Assert.Equal(edited with { scheduleName = renamed }, Assert.Single(ScheduleService.GetSchedule(renamed)));

        Assert.Throws<InvalidOperationException>(() =>
            ScheduleService.ChangeSchedule("edit", name, name, [original], [original], []));
    }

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
