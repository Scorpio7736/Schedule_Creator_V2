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
        if (!ValidateFields(staff))
        {
            return 2;
        }

        string name = middleName.Length == 0 ? $"{firstName} {lastName}" : $"{firstName} {middleName} {lastName}";
        if (!ConfirmWrite($"Adding {name} ({position}, {email})", confirmed))
        {
            return 1;
        }

        try
        {
            ConfigureDatabase();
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

    internal static int Edit(string[] options)
    {
        bool confirmed = options is [.., "--y"];
        if (confirmed)
        {
            options = options[..^1];
        }

        int staffId;
        string[] changes;
        AddStaffPrefill staff;
        try
        {
            (staffId, changes) = SplitEditOptions(options);
            if (changes.Length == 0)
            {
                throw new ArgumentException("Provide at least one staff field to change.");
            }

            staff = ParseFields(changes, allowEmptyMiddleName: true);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        if (!ValidateFields(staff))
        {
            return 2;
        }

        string preview = string.Join(", ", changes.Chunk(2)
            .Select(change => $"{change[0][2..]}: {(change[1].Length == 0 ? "(clear)" : change[1])}"));
        if (!ConfirmWrite($"Editing staff ID {staffId} ({preview})", confirmed))
        {
            return 1;
        }

        try
        {
            ConfigureDatabase();
            if (!DatabaseUpdate.UpdateStaffFields(staffId, staff.FirstName, staff.MiddleName, staff.LastName,
                staff.Position, staff.Email))
            {
                Console.Error.WriteLine($"No staff member found with ID {staffId}.");
                return 1;
            }

            Console.WriteLine($"Updated staff member {staffId}.");
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException or ArgumentException)
        {
            Console.Error.WriteLine($"Could not complete staff edit. {ex.Message}");
            return 1;
        }
    }

    internal static int Remove(string[] options)
    {
        string? decision = options.LastOrDefault() is "--y" or "--n" ? options[^1] : null;
        RemoveStaffSelection selection;
        try
        {
            selection = ParseRemoveSelection(decision is null ? options : options[..^1]);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        if (decision == "--n")
        {
            Console.Error.WriteLine("Cancelled. No changes were saved.");
            return 1;
        }

        try
        {
            int id;
            string target;
            if (selection.StaffId is int staffId)
            {
                id = staffId;
                target = $"staff ID {id}";
            }
            else
            {
                ConfigureDatabase();
                var matches = DatabaseRead.ReadStaff()
                    .Where(staff => string.Equals(staff.displayName, selection.Name, StringComparison.OrdinalIgnoreCase))
                    .Take(2).ToList();
                if (matches.Count != 1)
                {
                    Console.Error.WriteLine(matches.Count == 0
                        ? $"No staff member found with name '{selection.Name}'."
                        : $"Multiple staff members match '{selection.Name}'. Use --staff-id.");
                    return 1;
                }

                id = matches[0].id;
                target = $"{matches[0].displayName} (staff ID {id})";
            }

            if (!ConfirmWrite($"Removing {target}, deleting their availability and days off, "
                + "and unassigning their scheduled shifts", decision == "--y"))
            {
                return 1;
            }

            ConfigureDatabase();
            if (!DatabaseDelete.DeleteAllByID(id))
            {
                Console.Error.WriteLine($"No staff member found with ID {id}.");
                return 1;
            }

            Console.WriteLine($"Removed staff member {id}.");
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException or ArgumentException)
        {
            Console.Error.WriteLine($"Could not complete staff removal. {ex.Message}");
            return 1;
        }
    }

    internal static RemoveStaffSelection ParseRemoveSelection(string[] options)
    {
        if (options is ["--staff-id", var value] && int.TryParse(value, out int id) && id > 0)
        {
            return new RemoveStaffSelection(id, null);
        }

        if (options is ["--name", var name] && !string.IsNullOrWhiteSpace(name)
            && !name.StartsWith("--", StringComparison.Ordinal))
        {
            return new RemoveStaffSelection(null, name.Trim());
        }

        throw new ArgumentException("Provide --staff-id with a positive integer or --name with a display name.");
    }

    private static bool ValidateFields(AddStaffPrefill staff)
    {
        if (staff.FirstName?.Length > 50 || staff.MiddleName?.Length > 50
            || staff.LastName?.Length > 50 || staff.Email?.Length > 50)
        {
            Console.Error.WriteLine("Each name and the email must be 50 characters or fewer.");
            return false;
        }

        if (staff.Email is { } email && (!MailAddress.TryCreate(email, out var address) || address.Address != email))
        {
            Console.Error.WriteLine("Provide a valid student email address.");
            return false;
        }

        return true;
    }

    private static bool ConfirmWrite(string operation, bool confirmed)
    {
        Console.Error.WriteLine($"Warning: {operation} is a database write that cannot be undone.");
        if (confirmed)
        {
            return true;
        }

        if (Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Confirmation requires an interactive terminal. Append --y to confirm explicitly.");
            return false;
        }

        Console.Error.Write("Continue [Y/N]: ");
        if (string.Equals(Console.ReadLine()?.Trim(), "Y", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        Console.Error.WriteLine("Cancelled. No changes were saved.");
        return false;
    }

    private static void ConfigureDatabase()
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
    }

    internal static (int StaffId, string[] Changes) SplitEditOptions(string[] options)
    {
        int index = Array.IndexOf(options, "--staff-id");
        if (index < 0 || index % 2 != 0 || index + 1 >= options.Length
            || !int.TryParse(options[index + 1], out int staffId) || staffId <= 0)
        {
            throw new ArgumentException("Staff editing requires --staff-id with a positive integer.");
        }

        return (staffId, [.. options[..index], .. options[(index + 2)..]]);
    }

    internal static AddStaffPrefill ParseFields(string[] options, bool allowEmptyMiddleName = false)
    {
        var fields = new Dictionary<string, string>();
        for (int i = 0; i < options.Length; i += 2)
        {
            string option = options[i];
            if (option is not ("--first-name" or "--middle-name" or "--last-name" or "--position" or "--email"))
            {
                throw new ArgumentException($"Unknown staff option '{option}'. Run SCV2 --help for usage.");
            }

            if (i + 1 == options.Length || options[i + 1].StartsWith("--", StringComparison.Ordinal)
                || (string.IsNullOrWhiteSpace(options[i + 1])
                    && !(allowEmptyMiddleName && option == "--middle-name" && options[i + 1].Length == 0)))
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
