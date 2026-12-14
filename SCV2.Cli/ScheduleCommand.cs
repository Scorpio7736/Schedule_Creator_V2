using System.Configuration;
using System.Globalization;
using System.Transactions;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.Services.Database;
using Schedule_Creator_V2.Services.Scheduling;

namespace SCV2.Cli;

internal static class ScheduleCommand
{
    internal static int Create(string[] options)
    {
        string? decision = options.LastOrDefault() is "--y" or "--n" or "--dry-run" ? options[^1] : null;
        List<ScheduleRow> rows;
        try
        {
            rows = ParseManualShifts(decision is null ? options : options[..^1]);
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

        string name = rows[0].scheduleName;
        try
        {
            StaffCommand.ConfigureDatabase();
            if (ScheduleService.ScheduleNameExists(name))
            {
                throw new InvalidOperationException($"A schedule named '{name}' already exists.");
            }

            var staff = DatabaseRead.ReadStaff().ToDictionary(person => person.id);
            foreach (int staffId in rows.Select(row => row.staffID!.Value).Distinct())
            {
                if (!staff.ContainsKey(staffId))
                {
                    throw new ArgumentException($"No staff member found for ID {staffId}.");
                }
            }

            Console.WriteLine($"{name} ({rows.Count} shifts)");
            foreach (var row in rows)
            {
                var person = staff[row.staffID!.Value];
                Console.WriteLine(FormattableString.Invariant(
                    $"{row.dayOfWeek} {row.startTime:HH:mm}-{row.endTime:HH:mm}  {person.displayName} (ID {person.id})"));
            }

            if (decision == "--dry-run")
            {
                return 0;
            }

            if (!StaffCommand.ConfirmWrite($"Saving schedule '{name}' with {rows.Count} shifts", decision == "--y"))
            {
                return 1;
            }

            ScheduleService.SaveSchedule(rows);
            Console.WriteLine($"Saved schedule '{name}'.");
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException
            or ArgumentException or TransactionException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static List<ScheduleRow> ParseManualShifts(string[] options)
    {
        string? name = null;
        var rows = new List<ScheduleRow>();
        for (int index = 0; index < options.Length; index += 2)
        {
            string option = options[index];
            if (index + 1 == options.Length || options[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Expected a value for {option}.");
            }

            string value = options[index + 1];
            if (option == "--name" && name is null)
            {
                name = value.Trim();
                continue;
            }

            if (option != "--shift")
            {
                throw new ArgumentException($"Invalid schedule create option '{option}'.");
            }

            var parts = value.Split('=');
            var times = parts.Length == 3 ? parts[1].Split('-') : [];
            if (times.Length != 2
                || !Enum.TryParse(parts[0], ignoreCase: true, out DayOfWeek day)
                || !day.ToString().Equals(parts[0], StringComparison.OrdinalIgnoreCase)
                || !TimeOnly.TryParseExact(times[0], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
                || !TimeOnly.TryParseExact(times[1], "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end)
                || start >= end
                || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int staffId) || staffId <= 0)
            {
                throw new ArgumentException($"Invalid shift '{value}'. Use --shift Monday=14:45-18:15=27.");
            }

            rows.Add(new ScheduleRow(day, staffId, start, end, ""));
        }

        ScheduleService.ValidateScheduleName(name ?? "");
        if (rows.Count == 0 || rows.Distinct().Count() != rows.Count)
        {
            throw new ArgumentException("Provide one or more distinct --shift assignments.");
        }

        return rows.Select(row => row with { scheduleName = name! }).ToList();
    }

    internal static int Export(string[] options)
    {
        string name;
        string? requestedPath;
        bool useSaveDialog;
        try
        {
            (name, requestedPath, useSaveDialog) = options switch
            {
                ["--name", var value, "--out", var path] => (ParseViewName(["--name", value]), path, false),
                ["--out", var path, "--name", var value] => (ParseViewName(["--name", value]), path, false),
                ["--name", var value, "--save-dialog"] => (ParseViewName(["--name", value]), null, true),
                ["--save-dialog", "--name", var value] => (ParseViewName(["--name", value]), null, true),
                _ when options.Contains("--save-dialog") =>
                    throw new ArgumentException("Use --name <schedule> --save-dialog without --out."),
                _ => (ParseViewName(options), null, false)
            };
            if (requestedPath is not null && (string.IsNullOrWhiteSpace(requestedPath)
                || requestedPath.StartsWith("--", StringComparison.Ordinal)
                || !string.Equals(Path.GetExtension(requestedPath), ".png", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("Provide a .png file path for --out.");
            }
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        try
        {
            StaffCommand.ConfigureDatabase();
            name = ScheduleService.ResolveScheduleName(name, ScheduleService.GetScheduleNames());
            string currentDirectory = Directory.GetCurrentDirectory();
            string? output = useSaveDialog
                ? null
                : Path.GetFullPath(requestedPath ?? ScheduleImageExportService.BuildFileName(name), currentDirectory);
            if (output is not null && File.Exists(output))
            {
                Console.Error.WriteLine($"A file already exists at '{output}'. Choose another --out path.");
                return 1;
            }

            var result = new TaskCompletionSource<(string Path, byte[] Png)?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var renderer = new Thread(() =>
            {
                try
                {
                    string? chosenPath = useSaveDialog
                        ? ScheduleImageExportService.ChooseNewPngPath(name, currentDirectory)
                        : output;
                    result.SetResult(chosenPath is null ? null
                        : (chosenPath, ScheduleImageExportService.CreateSavedSchedulePng(name)));
                }
                catch (Exception ex)
                {
                    result.SetException(ex);
                }
            });
            renderer.SetApartmentState(ApartmentState.STA);
            renderer.Start();
            if (result.Task.GetAwaiter().GetResult() is not { } export)
            {
                Console.Error.WriteLine("Cancelled. No image was saved.");
                return 1;
            }

            using (var file = new FileStream(export.Path, FileMode.CreateNew, FileAccess.Write))
            {
                file.Write(export.Png);
            }

            Console.WriteLine(export.Path);
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException
            or ArgumentException or KeyNotFoundException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not export the schedule. {ex.Message}");
            return 1;
        }
    }

    internal static int Read(string action, string[] options)
    {
        string? requestedName;
        try
        {
            requestedName = action == "view" ? ParseViewName(options) : null;
            if (requestedName is null && options.Length != 0)
            {
                throw new ArgumentException("Schedule list takes no options.");
            }
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        try
        {
            StaffCommand.ConfigureDatabase();
            var names = ScheduleService.GetScheduleNames();
            if (requestedName is null)
            {
                Console.WriteLine(names.Count == 0
                    ? "No saved schedules."
                    : string.Join(Environment.NewLine, names.Order(StringComparer.OrdinalIgnoreCase)));
                return 0;
            }

            string name = ScheduleService.ResolveScheduleName(requestedName, names);
            var shifts = ScheduleService.GetSchedule(name);
            if (shifts.Count == 0)
            {
                throw new KeyNotFoundException($"No saved shifts found for '{name}'.");
            }

            var staffNames = shifts.Where(shift => shift.staffID.HasValue).Select(shift => shift.staffID!.Value)
                .Distinct().ToDictionary(id => id, ScheduleService.GetStaffDisplayName);
            Console.WriteLine($"{name} ({shifts.Count} shifts)");
            Console.WriteLine("Day\tStart\tEnd\tStaff");
            foreach (var shift in shifts.OrderBy(row => ((int)row.dayOfWeek + 6) % 7)
                .ThenBy(row => row.startTime).ThenBy(row => row.endTime).ThenBy(row => row.staffID))
            {
                string staff = shift.staffID is int id ? staffNames[id] : "Unassigned";
                Console.WriteLine(FormattableString.Invariant(
                    $"{shift.dayOfWeek}\t{shift.startTime:HH:mm}\t{shift.endTime:HH:mm}\t{staff}"));
            }

            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException
            or ArgumentException or KeyNotFoundException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static string ParseViewName(string[] options)
    {
        if (options is not ["--name", var name] || name.StartsWith("--", StringComparison.Ordinal))
        {
            throw new ArgumentException("Provide --name with the saved schedule name. Run SCV2 schedule list to see saved names.");
        }

        ScheduleService.ValidateScheduleName(name);
        return name.Trim();
    }

    internal static int Delete(string[] options)
    {
        return Delete(options, () =>
        {
            StaffCommand.ConfigureDatabase();
            return ScheduleService.GetScheduleNames();
        }, StaffCommand.ConfirmWrite, DatabaseDelete.DeleteScheduleByName);
    }

    internal static int Delete(string[] options, Func<IReadOnlyList<string>> getScheduleNames,
        Func<string, bool, bool> confirmWrite, Func<string, int> deleteSchedule)
    {
        string? decision = options.LastOrDefault() is "--y" or "--n" ? options[^1] : null;
        string requestedName;
        try
        {
            requestedName = ParseViewName(decision is null ? options : options[..^1]);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        if (decision == "--n")
        {
            Console.Error.WriteLine("Cancelled. No schedule was deleted.");
            return 1;
        }

        try
        {
            string name = ScheduleService.ResolveScheduleName(requestedName, getScheduleNames());
            if (!confirmWrite($"Deleting schedule '{name}' and all its saved shifts", decision == "--y"))
            {
                return 1;
            }

            if (deleteSchedule(name) == 0)
            {
                Console.Error.WriteLine($"No saved shifts found for '{name}'.");
                return 1;
            }

            Console.WriteLine($"Deleted schedule '{name}'.");
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException
            or ArgumentException or KeyNotFoundException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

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
