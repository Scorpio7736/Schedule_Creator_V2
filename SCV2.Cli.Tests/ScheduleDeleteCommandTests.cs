namespace SCV2.Cli.Tests;

public class ScheduleDeleteCommandTests
{
    private const string SavedName = "Winter Schedule";

    [Fact]
    public void ExplicitConfirmation_DeletesResolvedName()
    {
        var deleted = new List<string>();

        int exitCode = ScheduleCommand.Delete(["--name", "winter schedule", "--y"], () => [SavedName],
            (operation, confirmed) =>
            {
                Assert.Contains(SavedName, operation);
                Assert.True(confirmed);
                return true;
            }, name =>
            {
                deleted.Add(name);
                return 3;
            });

        Assert.Equal(0, exitCode);
        Assert.Equal(SavedName, Assert.Single(deleted));
    }

    [Fact]
    public void DeclinedConfirmation_DoesNotDelete()
    {
        int exitCode = ScheduleCommand.Delete(["--name", SavedName], () => [SavedName],
            (_, confirmed) =>
            {
                Assert.False(confirmed);
                return false;
            }, _ => throw new Xunit.Sdk.XunitException("Deletion should not run."));

        Assert.Equal(1, exitCode);
    }

    [Theory]
    [InlineData(new[] { "--name", SavedName, "--n" }, 1)]
    [InlineData(new[] { "--y" }, 2)]
    [InlineData(new[] { "--name", SavedName, "--y", "--n" }, 2)]
    public void CancelledOrInvalidOptions_DoNotAccessDatabase(string[] options, int expectedExitCode)
    {
        int exitCode = ScheduleCommand.Delete(options,
            () => throw new Xunit.Sdk.XunitException("The database should not be accessed."),
            (_, _) => throw new Xunit.Sdk.XunitException("Confirmation should not run."),
            _ => throw new Xunit.Sdk.XunitException("Deletion should not run."));

        Assert.Equal(expectedExitCode, exitCode);
    }

    [Fact]
    public void UnknownName_DoesNotRequestConfirmationOrDelete()
    {
        int exitCode = ScheduleCommand.Delete(["--name", "Unknown"], () => [SavedName],
            (_, _) => throw new Xunit.Sdk.XunitException("Confirmation should not run."),
            _ => throw new Xunit.Sdk.XunitException("Deletion should not run."));

        Assert.Equal(1, exitCode);
    }

    [Fact]
    public void NoRowsDeleted_ReturnsFailure()
    {
        int exitCode = ScheduleCommand.Delete(["--name", SavedName, "--y"], () => [SavedName],
            (_, _) => true, _ => 0);

        Assert.Equal(1, exitCode);
    }
}
