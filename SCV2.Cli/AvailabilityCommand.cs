using System.Configuration;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;

namespace SCV2.Cli;

internal static class AvailabilityCommand
{
    internal static int Run(string action, string[] options)
    {
        string? decision = options.LastOrDefault() is "--y" or "--n" ? options[^1] : null;
        if (decision is not null)
        {
            options = options[..^1];
        }

        AvailabilityPrefill draft;
        try
        {
            draft = Parse(action, options, allowRemove: true);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        var selection = draft.Staff;
        var ranges = draft.Ranges;

        if (decision == "--n")
        {
            Console.Error.WriteLine("Cancelled. No changes were saved.");
            return 1;
        }

        try
        {
            StaffCommand.ConfigureDatabase();
            int staffId;
            if (selection.StaffId is int id)
            {
                staffId = id;
            }
            else
            {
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

                staffId = matches[0].id;
            }

            string summary = string.Join(", ", ranges.Select(range =>
                FormattableString.Invariant($"{range.Day} {range.Start:HH:mm}-{range.End:HH:mm}")));
            string operation = action switch
            {
                "add-fresh" => $"Replacing all availability for staff ID {staffId} with {summary}",
                "add-to" => $"Adding {summary} to availability for staff ID {staffId}",
                "remove" => $"Removing {summary} from availability for staff ID {staffId}",
                _ => $"Clearing all availability for staff ID {staffId}"
            };

            if (!StaffCommand.ConfirmWrite(operation, decision == "--y"))
            {
                return 1;
            }

            var rows = ranges.Select(range => new Availability(staffId, range.Day, range.Start, range.End)).ToArray();
            if (action == "remove")
            {
                if (!DatabaseAvailability.RemoveRange(rows[0]))
                {
                    Console.Error.WriteLine($"No exact availability range matched {summary} for staff ID {staffId}.");
                    return 1;
                }

                Console.WriteLine($"Removed {summary} for staff ID {staffId}.");
                return 0;
            }

            if (!DatabaseAvailability.Save(staffId, clearExisting: action != "add-to", rows))
            {
                Console.Error.WriteLine($"No staff member found with ID {staffId}.");
                return 1;
            }

            Console.WriteLine($"Updated availability for staff ID {staffId}.");
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException or ArgumentException)
        {
            Console.Error.WriteLine($"Could not update availability. {ex.Message}");
            return 1;
        }
    }

    internal static AvailabilityPrefill Parse(string action, string[] options, bool allowRemove = false)
    {
        if (action is not ("add-fresh" or "add-to" or "reset") && !(allowRemove && action == "remove"))
        {
            throw new ArgumentException(allowRemove
                ? "Use add-fresh, add-to, remove, or reset for availability."
                : "Use add-fresh, add-to, or reset for availability.");
        }

        var ranges = new List<AvailabilityRange>();

        var selection = StaffCommand.ParseSelection(options.Take(2).ToArray());
        if (action == "remove" && options.Length != 4)
        {
            throw new ArgumentException("Availability remove requires exactly one --range such as Monday=09:00-12:00.");
        }

        if ((action == "reset") != (options.Length == 2))
        {
            throw new ArgumentException(action == "reset"
                ? "Availability reset takes only a staff selector and optional confirmation."
                : "Provide at least one --range such as Monday=09:00-12:00.");
        }

        for (int i = 2; i < options.Length; i += 2)
        {
            if (options[i] != "--range" || i + 1 >= options.Length)
            {
                throw new ArgumentException("Expected --range followed by a day and time range.");
            }

            ranges.Add(ParseRange(options[i + 1]));
        }

        return new AvailabilityPrefill(action, selection, ranges.ToArray());
    }

    internal static AvailabilityRange ParseRange(string value)
    {
        var parts = value.Split(['=', '-']);
        if (parts.Length != 3
            || !Enum.GetNames<DayOfWeek>().Contains(parts[0], StringComparer.OrdinalIgnoreCase)
            || !TimeOnly.TryParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
            || !TimeOnly.TryParseExact(parts[2], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end)
            || start >= end)
        {
            throw new ArgumentException($"Invalid range '{value}'. Use Monday=09:00-12:00 with the start before the end.");
        }

        return new AvailabilityRange(Enum.Parse<DayOfWeek>(parts[0], ignoreCase: true), start, end);
    }
}
