namespace Schedule_Creator_V2.Tests.Services.Database;

public class TestDatabaseGuardTests
{
    [Fact]
    public void TestConfigurationTargetsDedicatedDatabase()
    {
        TestDatabaseGuard.RequireConfiguredTestDatabase();
    }

    [Theory]
    [InlineData(@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=Schedule_Creator_V2")]
    [InlineData(@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master")]
    [InlineData(@"Data Source=OtherServer;Initial Catalog=Schedule_Creator_V2_Tests")]
    [InlineData(@"Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=Schedule_Creator_V2_Tests;AttachDbFilename=C:\App.mdf")]
    public void RejectsUnsafeTargetsWithoutConnecting(string connectionString)
    {
        Assert.Throws<InvalidOperationException>(() =>
            TestDatabaseGuard.RequireLocalCatalog(connectionString, "Schedule_Creator_V2_Tests"));
    }
}
