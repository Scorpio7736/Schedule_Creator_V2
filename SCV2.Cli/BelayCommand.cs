using System.Configuration;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;

namespace SCV2.Cli;

internal static class BelayCommand
{
    internal static int Run(string action, string[] options)
    {
        string? decision = options.LastOrDefault() is "--y" or "--n" ? options[^1] : null;
        BelayCertificationDraft draft;
        try
        {
            draft = Parse(action, decision is null ? options : options[..^1]);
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
            string operation = draft.IsCertified
                ? FormattableString.Invariant($"Setting belay certification for {target} from {draft.CertifiedOn:yyyy-MM-dd} through {draft.ExpiresOn:yyyy-MM-dd}")
                : $"Removing belay certification and its dates for {target}";
            if (!StaffCommand.ConfirmWrite(operation, decision == "--y"))
            {
                return 1;
            }

            if (!DatabaseUpdate.UpdateBelayCert(staff.id, draft.IsCertified, draft.CertifiedOn, draft.ExpiresOn))
            {
                Console.Error.WriteLine($"No staff member found with ID {staff.id}.");
                return 1;
            }

            Console.WriteLine(draft.IsCertified ? $"Saved belay certification for {target}." : $"Removed belay certification for {target}.");
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static BelayCertificationDraft Parse(string action, string[] options)
    {
        if (action is not ("set" or "remove"))
        {
            throw new ArgumentException("Use set or remove for belay certification.");
        }

        var selection = StaffCommand.ParseSelection(options.Take(2).ToArray());
        if (action == "remove")
        {
            if (options.Length != 2)
            {
                throw new ArgumentException("Belay removal takes only a staff selector and optional confirmation in the terminal.");
            }

            return new BelayCertificationDraft(selection, null, null);
        }

        var dates = new Dictionary<string, DateOnly>();
        for (int i = 2; i < options.Length; i += 2)
        {
            string option = options[i];
            if (option is not ("--certified-on" or "--expires-on")
                || i + 1 >= options.Length
                || !DateOnly.TryParseExact(options[i + 1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                || !dates.TryAdd(option, date))
            {
                throw new ArgumentException("Use --certified-on and --expires-on at most once each, with dates in YYYY-MM-DD format.");
            }
        }

        var certifiedOn = dates.GetValueOrDefault("--certified-on", BelayCertificationDraft.DefaultCertifiedOn);
        var expiresOn = dates.GetValueOrDefault("--expires-on", BelayCertificationDraft.DefaultExpiresOn);
        if (expiresOn < certifiedOn)
        {
            throw new ArgumentException("The expiration date must be on or after the certification date.");
        }

        return new BelayCertificationDraft(selection, certifiedOn, expiresOn);
    }
}
