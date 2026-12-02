using System;
using System.Transactions;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Services.Database;
using Xunit;

namespace Schedule_Creator_V2.Tests.Services.Database;

public sealed class JobHoursCommandTests : IClassFixture<DatabaseCreateTestFixture>
{
    [Fact]
    public void SetRemoveAndResetKeepTheRestOfTheWeekIntactUntilReset()
    {
        using var rollback = new TransactionScope();
        var monday = new JobSettings(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(17, 0));
        var friday = new JobSettings(DayOfWeek.Friday, new TimeOnly(10, 0), new TimeOnly(14, 0));
        var updated = monday with { closingTime = new TimeOnly(18, 0) };

        DatabaseJobHours.Save([monday], [], replaceAll: true);
        DatabaseJobHours.Save([updated, friday], [], replaceAll: false);
        var hours = DatabaseRead.ReadJobSettings();
        Assert.Equal(2, hours.Count);
        Assert.Contains(updated, hours);
        Assert.Contains(friday, hours);

        DatabaseJobHours.Save([], [DayOfWeek.Monday], replaceAll: false);
        Assert.Equal(friday, Assert.Single(DatabaseRead.ReadJobSettings()));

        DatabaseJobHours.Save([], [], replaceAll: true);
        Assert.Empty(DatabaseRead.ReadJobSettings());
    }
}
