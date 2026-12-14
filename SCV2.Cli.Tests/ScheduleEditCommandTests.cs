using Schedule_Creator_V2.Models.Records;

namespace SCV2.Cli.Tests;

public class ScheduleEditCommandTests
{
    private const string Name = "Test schedule";
    private static readonly ScheduleRow Original = new(DayOfWeek.Monday, 27, new TimeOnly(14, 45), new TimeOnly(18, 15), Name);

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
