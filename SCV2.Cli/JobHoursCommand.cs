using System.Configuration;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;

namespace SCV2.Cli;

internal static class JobHoursCommand
{
    internal static int Run(string action, string[] options)
    {
        try
        {
            if (action == "list")
            {
                if (options.Length != 0)
                {
                    throw new ArgumentException("Job Hours list takes no options.");
                }

                StaffCommand.ConfigureDatabase();
                var hours = DatabaseRead.ReadJobSettings();
                Console.WriteLine(hours.Count == 0 ? "No job hours are saved." : Describe(hours));
                return 0;
            }

            string? decision = options.LastOrDefault() is "--y" or "--n" ? options[^1] : null;
            var draft = Parse(action, decision is null ? options : options[..^1]);
            if (decision == "--n")
            {
                Console.Error.WriteLine("Cancelled. No changes were saved.");
                return 1;
            }

            string operation = action switch
            {
                "set" => $"Setting job hours for {Describe(draft.Hours).Replace(Environment.NewLine, ", ")}",
                "remove" => $"Removing job hours for {string.Join(", ", draft.Days)}",
                _ => "Clearing all job hours"
            };
            if (!StaffCommand.ConfirmWrite(operation, decision == "--y"))
            {
                return 1;
            }

            StaffCommand.ConfigureDatabase();
            DatabaseJobHours.Save(draft.Hours, draft.Days, replaceAll: action == "reset");
            Console.WriteLine("Job hours updated.");
            return 0;
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException
            or System.Transactions.TransactionException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static JobHoursDraft Parse(string action, string[] options)
    {
        if (action is not ("set" or "remove" or "reset"))
        {
            throw new ArgumentException("Use job-hours list, set, remove, or reset.");
        }

        var hours = new List<JobSettings>();
        var days = new List<DayOfWeek>();
        for (int i = 0; i < options.Length; i += 2)
        {
            if (i + 1 < options.Length && action == "set" && options[i] == "--range")
            {
                var range = AvailabilityCommand.ParseRange(options[i + 1]);
                hours.Add(new JobSettings(range.Day, range.Start, range.End));
            }
            else if (i + 1 < options.Length && action == "remove" && options[i] == "--day"
                && Enum.GetNames<DayOfWeek>().Contains(options[i + 1], StringComparer.OrdinalIgnoreCase))
            {
                days.Add(Enum.Parse<DayOfWeek>(options[i + 1], ignoreCase: true));
            }
            else
            {
                throw new ArgumentException("Use --range Monday=09:00-17:00 with set or --day Monday with remove. Reset takes no options.");
            }
        }

        var draft = new JobHoursDraft(action, hours.ToArray(), days.ToArray());
        if (!draft.IsValid)
        {
            throw new ArgumentException("Provide at least one day for set or remove, with each day specified once.");
        }

        return draft;
    }

    private static string Describe(IEnumerable<JobSettings> hours) => string.Join(Environment.NewLine,
        hours.OrderBy(row => row.dayOfWeek).Select(row =>
            FormattableString.Invariant($"{row.dayOfWeek}: {row.openingTime:HH:mm}-{row.closingTime:HH:mm}")));
}
