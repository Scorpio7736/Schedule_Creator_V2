using System.Configuration;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;

namespace SCV2.Cli;

internal static class DaysOffCommand
{
    internal static int View(string[] options)
    {
        DaysOffFilter filter;
        try
        {
            filter = ParseFilter(options);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        try
        {
            StaffCommand.ConfigureDatabase();
            int? id = filter.Staff?.Resolve(DatabaseRead.ReadStaff()).id;
            var entries = DatabaseDaysOff.Read(id, filter.Date);
            if (entries.Count == 0)
            {
                Console.WriteLine("No saved days off match the filter.");
                return 0;
            }

            Console.WriteLine("Date\tStaff\tReason");
            foreach (var entry in entries)
            {
                Console.WriteLine(FormattableString.Invariant($"{entry.date:yyyy-MM-dd}\t{entry.fName} {entry.lName}\t{entry.reason}"));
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

    internal static DaysOffFilter ParseFilter(string[] options)
    {
        if (options is ["--date", var value] && TryDate(value, out var date))
        {
            return new DaysOffFilter(null, date);
        }

        if (options is ["--name" or "--staff-id", _])
        {
            return new DaysOffFilter(StaffCommand.ParseSelection(options), null);
        }

        throw new ArgumentException("Choose one filter: --name, --staff-id, or --date YYYY-MM-DD.");
    }

    internal static int Run(string[] options, bool remove)
    {
        string? decision = options.LastOrDefault() is "--y" or "--n" ? options[^1] : null;
        DaysOffDraft draft;
        try
        {
            draft = Parse(decision is null ? options : options[..^1], remove);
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
            StaffCommand.ConfigureDatabase();
            var staff = draft.Staff.Resolve(DatabaseRead.ReadStaff());
            string target = $"{staff.displayName} (staff ID {staff.id})";
            string dates = draft.Start == draft.End
                ? FormattableString.Invariant($"{draft.Start:yyyy-MM-dd}")
                : FormattableString.Invariant($"{draft.Start:yyyy-MM-dd} through {draft.End:yyyy-MM-dd}");
            string operation = remove
                ? $"Removing saved days off for {target} on {dates}"
                : $"Saving days off for {target} on {dates} (replacing any entries on those dates)";
            if (!StaffCommand.ConfirmWrite(operation, decision == "--y"))
            {
                return 1;
            }

            int affected = remove
                ? DatabaseDaysOff.Remove(staff.id, draft.Start, draft.End)
                : DatabaseDaysOff.Save(staff.id, draft.Start, draft.End, draft.Reason) ? 1 : -1;
            if (affected < 0)
            {
                Console.Error.WriteLine($"No staff member found with ID {staff.id}.");
                return 1;
            }

            Console.WriteLine(remove
                ? affected == 0
                    ? $"No saved days off for {target} on {dates}."
                    : $"Removed {affected} day-off entries for {target} on {dates}."
                : $"Saved days off for {target} on {dates}.");
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException
            or ArgumentException or KeyNotFoundException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static DaysOffDraft Parse(string[] options, bool remove = false)
    {
        var staff = StaffCommand.ParseSelection(options.Take(2).ToArray());
        var fields = new Dictionary<string, string>();
        for (int i = 2; i < options.Length; i += 2)
        {
            string field = options[i];
            if (field is not ("--date" or "--start" or "--end" or "--reason")
                || i + 1 >= options.Length || options[i + 1].StartsWith("--", StringComparison.Ordinal)
                || !fields.TryAdd(field, options[i + 1]))
            {
                throw new ArgumentException("Use --date, --start, --end, or --reason at most once each, with a value.");
            }
        }

        DateOnly start;
        DateOnly end;
        if (fields.TryGetValue("--date", out string? date)
            && !fields.ContainsKey("--start") && !fields.ContainsKey("--end") && TryDate(date, out start))
        {
            end = start;
        }
        else if (date is not null || !TryDate(fields.GetValueOrDefault("--start"), out start)
            || !TryDate(fields.GetValueOrDefault("--end"), out end))
        {
            throw new ArgumentException("Use --date YYYY-MM-DD or both --start YYYY-MM-DD and --end YYYY-MM-DD.");
        }

        if (start > end)
        {
            throw new ArgumentException("The end date must be on or after the start date.");
        }

        string reason = fields.GetValueOrDefault("--reason") ?? string.Empty;
        if (remove && fields.ContainsKey("--reason"))
        {
            throw new ArgumentException("Remove Days Off accepts dates only. Omit --reason.");
        }

        if (reason.Length > DatabaseDaysOff.MaxReasonLength)
        {
            throw new ArgumentException($"The reason must be {DatabaseDaysOff.MaxReasonLength} characters or fewer.");
        }

        return new DaysOffDraft(staff, start, end, reason);
    }

    private static bool TryDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
