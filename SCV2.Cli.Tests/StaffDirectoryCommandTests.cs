using System.Text.Json;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Navigation;

namespace SCV2.Cli.Tests;

public sealed class StaffDirectoryCommandTests
{
    [Fact]
    public void StaffDirectorySearchUsesItsOwnNavigationRequest()
    {
        string request = StaffCommand.BuildDirectoryRequest(["--search", "  Shift Lead  "]);

        Assert.StartsWith(NavigationProtocol.StaffSearchPrefix, request);
        Assert.Equal("Shift Lead", JsonSerializer.Deserialize<string>(request[NavigationProtocol.StaffSearchPrefix.Length..]));
        Assert.Equal(NavigationProtocol.StaffLookupPrefix + JsonSerializer.Serialize(new RemoveStaffSelection(27, null)),
            StaffCommand.BuildDirectoryRequest(["--staff-id", "27"]));
    }

    [Fact]
    public void StaffDirectorySearchRejectsMissingQueriesAndExactSelectors()
    {
        Assert.Throws<ArgumentException>(() => StaffCommand.BuildDirectoryRequest(["--search"]));
        Assert.Throws<ArgumentException>(() => StaffCommand.BuildDirectoryRequest(["--search", "   "]));
        Assert.Throws<ArgumentException>(() => StaffCommand.BuildDirectoryRequest(["--search", "Avery", "--staff-id", "27"]));
    }

    [Theory]
    [InlineData("averY lee chen", true)]
    [InlineData("Avery Chen", true)]
    [InlineData("example.invalid", true)]
    [InlineData("Shift Lead", true)]
    [InlineData("Shift_Lead", true)]
    [InlineData("Attendant", false)]
    public void StaffDirectoryMatchesNamesEmailAndPosition(string query, bool expected)
    {
        var staff = new Staff(27, "Avery", "Lee", "Chen", Positions.Shift_Lead,
            "avery@example.invalid", false, null, null);

        Assert.Equal(expected, staff.MatchesDirectorySearch(query));
    }
}
