using System.Configuration;
using System.Net.Mail;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;

namespace SCV2.Cli;

internal static class StaffCommand
{
    internal static int Add(string[] options)
    {
        bool confirmed = options is [.., "--y"];
        AddStaffPrefill staff;
        try
        {
            staff = ParseFields(confirmed ? options[..^1] : options);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        if (staff is not { FirstName: { } firstName, LastName: { } lastName,
            Position: { } position, Email: { } email })
        {
            Console.Error.WriteLine("Staff creation requires --first-name, --last-name, --position, and --email.");
            return 2;
        }

        string middleName = staff.MiddleName ?? string.Empty;
        if (firstName.Length > 50 || middleName.Length > 50 || lastName.Length > 50 || email.Length > 50)
        {
            Console.Error.WriteLine("Each name and the email must be 50 characters or fewer.");
            return 2;
        }

        if (!MailAddress.TryCreate(email, out var address) || address.Address != email)
        {
            Console.Error.WriteLine("Provide a valid student email address.");
            return 2;
        }

        string name = middleName.Length == 0 ? $"{firstName} {lastName}" : $"{firstName} {middleName} {lastName}";
        Console.Error.WriteLine($"Warning: Adding {name} ({position}, {email}) is a database write that cannot be undone.");
        if (!confirmed)
        {
            if (Console.IsInputRedirected)
            {
                Console.Error.WriteLine("Confirmation requires an interactive terminal. Append --y to confirm explicitly.");
                return 1;
            }

            Console.Error.Write("Continue [Y/N]: ");
            if (!string.Equals(Console.ReadLine()?.Trim(), "Y", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine("Cancelled. No staff record was added.");
                return 1;
            }
        }

        try
        {
            var config = ConfigurationManager.OpenMappedExeConfiguration(new ExeConfigurationFileMap
            {
                ExeConfigFilename = typeof(DatabaseCreate).Assembly.Location + ".config"
            }, ConfigurationUserLevel.None);
            string? connectionString = config.ConnectionStrings.ConnectionStrings["LocalDbConnection"]?.ConnectionString;
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("The desktop app configuration has no LocalDbConnection.");
            }

            Database.SetConnectionString(connectionString);
            DatabaseCreate.CreateStaff(firstName, middleName, lastName, position,
                profilePicture: null, email: email, isBelayCertified: false);
            Console.WriteLine($"Added staff member {name}.");
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException or ArgumentException)
        {
            Console.Error.WriteLine($"Could not complete staff creation. {ex.Message}");
            return 1;
        }
    }

    internal static AddStaffPrefill ParseFields(string[] options)
    {
        var fields = new Dictionary<string, string>();
        for (int i = 0; i < options.Length; i += 2)
        {
            string option = options[i];
            if (option is not ("--first-name" or "--middle-name" or "--last-name" or "--position" or "--email"))
            {
                throw new ArgumentException($"Unknown Add Staff option '{option}'. Run SCV2 --help for usage.");
            }

            if (i + 1 == options.Length || string.IsNullOrWhiteSpace(options[i + 1])
                || options[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Expected a value for {option}.");
            }

            if (!fields.TryAdd(option, options[i + 1]))
            {
                throw new ArgumentException($"Option {option} can only be specified once.");
            }
        }

        Positions? position = null;
        if (fields.TryGetValue("--position", out string? positionValue))
        {
            string name = positionValue.Replace(' ', '_').Replace('-', '_');
            if (!Enum.GetNames<Positions>().Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Unknown job position '{positionValue}'. Run SCV2 --help for valid positions.");
            }

            position = Enum.Parse<Positions>(name, ignoreCase: true);
        }

        return new AddStaffPrefill(
            fields.GetValueOrDefault("--first-name"), fields.GetValueOrDefault("--middle-name"),
            fields.GetValueOrDefault("--last-name"), position, fields.GetValueOrDefault("--email"));
    }
}
