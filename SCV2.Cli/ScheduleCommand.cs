using System.Configuration;
using System.Globalization;
using System.Transactions;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.Services.Scheduling;

namespace SCV2.Cli;

internal static class ScheduleCommand
{
    internal static int Generate(string[] options)
    {
        string? decision = options.LastOrDefault() is "--y" or "--n" or "--dry-run" ? options[^1] : null;
        BuildScheduleDraft draft;
        try
        {
            draft = Parse(decision is null ? options : options[..^1], generate: true);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        if (decision == "--n")
        {
            Console.Error.WriteLine("Cancelled. No schedule was saved.");
            return 1;
        }

        try
        {
            StaffCommand.ConfigureDatabase();
            var shifts = ScheduleGeneratorService.GenerateDraft(draft.Name, draft.Templates, draft.ExcludedStaffIds);
            int unassigned = shifts.Count(shift => shift.staffID is null);
            Console.WriteLine($"Generated {shifts.Count} shifts for '{draft.Name}' ({unassigned} unassigned).");
            foreach (var shift in shifts)
            {
                Console.WriteLine(FormattableString.Invariant(
                    $"{shift.dayOfWeek} {shift.startTime:HH:mm}-{shift.endTime:HH:mm}  {(shift.staffID is int id ? $"Staff ID {id}" : "Unassigned")}"));
            }

            if (decision == "--dry-run")
            {
                return 0;
            }

            if (!StaffCommand.ConfirmWrite($"Saving schedule '{draft.Name}' with {shifts.Count} shifts", decision == "--y"))
            {
                return 1;
            }

            ScheduleService.SaveSchedule(shifts);
            Console.WriteLine($"Saved schedule '{draft.Name}'.");
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException
            or ArgumentException or TransactionException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static BuildScheduleDraft Parse(string[] options, bool generate)
    {
        string? name = null;
        var templates = new List<AutoGenShiftTemplate>();
        var excludedStaffIds = new HashSet<int>();
        for (int i = 0; i < options.Length; i += 2)
        {
            string option = options[i];
            if (i + 1 >= options.Length || options[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Expected a value for {option}.");
            }

            string value = options[i + 1];
            switch (option)
            {
                case "--name" when name is null:
                    name = value.Trim();
                    break;
                case "--shift" when generate:
                    templates.Add(ParseTemplate(value));
                    break;
                case "--exclude-staff-id" when generate && int.TryParse(value, out int id) && id > 0:
                    excludedStaffIds.Add(id);
                    break;
                default:
                    throw new ArgumentException($"Invalid schedule option '{option}'. Run SCV2 --help for usage.");
            }
        }

        ScheduleService.ValidateScheduleName(name ?? string.Empty);
        if (templates.Count > ScheduleGeneratorService.MaxShiftsPerDay)
        {
            throw new ArgumentException($"Provide at most {ScheduleGeneratorService.MaxShiftsPerDay} shift templates.");
        }

        return new BuildScheduleDraft(name!, generate, templates.ToArray(), excludedStaffIds.ToArray());
    }

    private static AutoGenShiftTemplate ParseTemplate(string value)
    {
        var parts = value.Split('=', 2);
        var times = parts.Length == 2 ? parts[1].Split('-') : [];
        if (times.Length == 2
            && TimeOnly.TryParseExact(times[0], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
            && TimeOnly.TryParseExact(times[1], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end)
            && start < end)
        {
            if (parts[0].Equals("leadership", StringComparison.OrdinalIgnoreCase))
            {
                return new AutoGenShiftTemplate(start, end, AutoGenShiftType.Leadership);
            }

            if (parts[0].Equals("any-staff", StringComparison.OrdinalIgnoreCase))
            {
                return new AutoGenShiftTemplate(start, end, AutoGenShiftType.AnyStaff);
            }
        }

        throw new ArgumentException($"Invalid shift '{value}'. Use leadership=14:45-17:45 or any-staff=14:45-18:15.");
    }
}
