namespace Schedule_Creator_V2.Tests.Views;

public class DeletionConfirmationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConfirmingWithSkip_SkipsOnlyThatPromptForThatSession(bool schedule)
    {
        var session = new DeletionConfirmation();
        var nextSession = new DeletionConfirmation();

        Assert.True(Confirm(session, schedule, () => (true, true)));
        Assert.True(Confirm(session, schedule, () => throw new InvalidOperationException("Prompt should be skipped.")));
        Assert.False(Confirm(session, !schedule, () => (false, false)));
        Assert.False(Confirm(nextSession, schedule, () => (false, false)));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void WithoutConfirmedOptOut_PromptsAgain(bool confirmed, bool skip)
    {
        var session = new DeletionConfirmation();

        Assert.Equal(confirmed, session.ConfirmSchedule(() => (confirmed, skip)));
        Assert.False(session.ConfirmSchedule(() => (false, false)));
    }

    private static bool Confirm(DeletionConfirmation session, bool schedule,
        Func<(bool Confirmed, bool SkipForSession)> prompt)
    {
        return schedule ? session.ConfirmSchedule(prompt) : session.ConfirmStaff(prompt);
    }
}
