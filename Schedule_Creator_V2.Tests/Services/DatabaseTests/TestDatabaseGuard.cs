using System.Configuration;
using Microsoft.Data.SqlClient;

namespace Schedule_Creator_V2.Tests.Services.Database;

internal static class TestDatabaseGuard
{
    internal static void RequireConfiguredTestDatabase()
    {
        // VSTest hosts the assembly in another executable with its own configuration.
        var configFile = new ExeConfigurationFileMap
        {
            ExeConfigFilename = typeof(TestDatabaseGuard).Assembly.Location + ".config"
        };
        var configuration = ConfigurationManager.OpenMappedExeConfiguration(configFile, ConfigurationUserLevel.None);
        var connectionString = configuration.ConnectionStrings.ConnectionStrings["LocalDbConnection"]?.ConnectionString
            ?? throw new InvalidOperationException("The test LocalDbConnection setting is missing.");
        RequireLocalCatalog(connectionString, "Schedule_Creator_V2_Tests");
    }

    internal static void RequireLocalCatalog(string connectionString, string expectedCatalog)
    {
        var settings = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(settings.DataSource, @"(localdb)\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(settings.InitialCatalog, expectedCatalog, StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(settings.AttachDBFilename))
        {
            throw new InvalidOperationException(
                $"Database tests require the dedicated LocalDB catalog '{expectedCatalog}' without an attached file.");
        }
    }
}
