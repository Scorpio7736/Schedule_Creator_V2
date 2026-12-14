using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Navigation;

namespace SCV2.Cli.Tests;

public class ScheduleEditCommandTests
{
    private const string Name = "Test schedule";
    private static readonly ScheduleRow Original = new(DayOfWeek.Monday, 27, new TimeOnly(14, 45), new TimeOnly(18, 15), Name);

    [Theory]
    [InlineData("schedules", NavigationProtocol.ViewSchedule, "Schedules")]
    [InlineData("view-schedule", NavigationProtocol.ViewSchedule, "Schedules")]
    [InlineData("New-Schedule", NavigationProtocol.BuildSchedule, "New Schedule")]
    [InlineData("build-schedule", NavigationProtocol.BuildSchedule, "New Schedule")]
    [InlineData("job-hours", NavigationProtocol.JobHours, "Job Hours")]
    public void SchedulePageNamesUseCompatibleNavigationKeys(string command, string expectedKey, string expectedLabel)
    {
        string page = NavigationProtocol.NormalizePageName(command);

        Assert.Equal(expectedKey, page);
        Assert.Equal(expectedLabel, NavigationProtocol.Pages[page]);
    }

    [Fact]
    public void ReplacesExactShiftAndKeepsAnOverlappingAssignment()
    {
        var overlapping = Original with { staffID = 42 };
        var replacement = Original with { staffID = null, startTime = new TimeOnly(15, 0) };

        var result = ScheduleCommand.ApplyEdits(Name, [Original, overlapping], [(Original, replacement)]);

        Assert.Equal(new[] { overlapping, replacement }, result);
    }

    [Fact]
    public void RejectsAnAmbiguousExactMatch()
    {
        Assert.Throws<ArgumentException>(() =>
            ScheduleCommand.ApplyEdits(Name, [Original, Original], [(Original, null)]));
    }

    [Fact]
    public void RejectsRemovingTheLastShift()
    {
        Assert.Throws<ArgumentException>(() =>
            ScheduleCommand.ApplyEdits(Name, [Original], [(Original, null)]));
    }
}
