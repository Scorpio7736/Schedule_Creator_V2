using System.Configuration;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Email;

namespace SCV2.Cli;

internal static class CustomEmailCommand
{
    internal static int Export(string template, string[] options)
    {
        CustomEmailDraft draft;
        string? output;
        try
        {
            (draft, output) = Parse(template, options, export: true);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        try
        {
            string path = Path.GetFullPath(output!);
            if (File.Exists(path))
            {
                Console.Error.WriteLine($"A file already exists at '{path}'. Choose another --out path.");
                return 1;
            }

            var roster = new List<Schedule_Creator_V2.Models.Staff>();
            if (draft.To.Length > 0 || draft.Cc.Length > 0)
            {
                StaffCommand.ConfigureDatabase();
                roster = EmailStaffService.LoadStaff();
            }

            var (to, cc) = CustomEmailDraftService.ResolveRecipients(draft, roster);
            var custom = EmailTypeService.CreateEmailTypes().Single(type => type.displayName == draft.Template);
            CustomEmailDraftService.Apply(custom, draft);
            EmlEmailService.SaveNewDraft(path, to, cc, EmailContentService.BuildSubject(custom),
                EmailContentService.BuildHtmlBody(custom));
            Console.WriteLine(path);
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException
            or ArgumentException or KeyNotFoundException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save the email draft. {ex.Message}");
            return 1;
        }
    }

    internal static (CustomEmailDraft Draft, string? Output) Parse(string template, string[] options, bool export = false)
    {
        bool interviewOffer = template == CustomEmailDraftService.InterviewOfferTemplate;
        bool scheduleAnnouncement = template == CustomEmailDraftService.ScheduleAnnouncementTemplate;
        var fields = new Dictionary<string, string>();
        var appearance = new Dictionary<string, string>();
        var sections = new HashSet<string>(StringComparer.Ordinal);
        var sectionInputs = new Dictionary<string, List<string>>();
        var to = new List<RemoveStaffSelection>();
        var cc = new List<RemoveStaffSelection>();
        var jobs = new List<string>();
        var toAddresses = new List<string>();
        var ccAddresses = new List<string>();
        for (int i = 0; i < options.Length; i += 2)
        {
            string option = options[i];
            if (option == "--headerimg")
            {
                option = "--header-image";
            }
            if (i + 1 >= options.Length || string.IsNullOrWhiteSpace(options[i + 1]))
            {
                throw new ArgumentException($"Expected a value for '{option}'.");
            }

            string value = options[i + 1];
            if (option == "--job" && interviewOffer)
            {
                jobs.Add(value.Trim());
            }
            else if ((option is "--to-email" or "--cc-email") && interviewOffer)
            {
                (option == "--to-email" ? toAddresses : ccAddresses).Add(value.Trim());
            }
            else if (option == "--section")
            {
                string name = value.Trim().ToLowerInvariant();
                if (!CustomEmailSections.Fields.ContainsKey(name) || !sections.Add(name))
                {
                    throw new ArgumentException($"Unknown or repeated section '{value}'. Choose image, announcements, request, or attachments.");
                }
            }
            else if (CustomEmailSections.Fields.Values.Any(flags => flags.Contains(option)))
            {
                if (!sectionInputs.TryGetValue(option, out var values))
                {
                    values = [];
                    sectionInputs.Add(option, values);
                }
                else if (!CustomEmailSections.CanRepeat(option))
                {
                    throw new ArgumentException($"Option '{option}' can only be supplied once.");
                }

                values.Add(option == "--image-source" ? CustomEmailDraftService.NormalizeImageArgument(value) : value);
            }
            else if (option is "--to" or "--to-id" or "--cc" or "--cc-id")
            {
                string selector = option.EndsWith("-id", StringComparison.Ordinal) ? "--staff-id" : "--name";
                (option.StartsWith("--to", StringComparison.Ordinal) ? to : cc)
                    .Add(StaffCommand.ParseSelection([selector, value]));
            }
            else if (CustomEmailDraftService.AppearanceFlags.Contains(option))
            {
                string setting = option is "--header-image" or "--footer-image"
                    ? CustomEmailDraftService.NormalizeImageArgument(value)
                    : value;
                if (!appearance.TryAdd(option, setting))
                {
                    throw new ArgumentException($"Option '{option}' can only be supplied once.");
                }
            }
            else if ((option is not ("--subject" or "--body" or "--heading" or "--greeting")
                && !(scheduleAnnouncement && option is ("--schedule" or "--start-date" or "--end-date"))
                && !(export && option == "--out")) || !fields.TryAdd(option, value))
            {
                throw new ArgumentException($"Invalid or repeated option '{option}'. Run SCV2 --help for usage.");
            }
        }

        if (template == CustomEmailDraftService.AnnouncementsTemplate)
        {
            sections.Add("announcements");
        }

        ScheduleAnnouncementDraft? schedule = null;
        if (scheduleAnnouncement)
        {
            sections.Add("image");
            sections.Add("request");
            schedule = new ScheduleAnnouncementDraft(fields.GetValueOrDefault("--schedule")?.Trim(),
                ParseDate(fields, "--start-date"), ParseDate(fields, "--end-date"));
        }

        foreach (var (section, flags) in CustomEmailSections.Fields)
        {
            if (!sections.Contains(section) && flags.Any(sectionInputs.ContainsKey))
            {
                throw new ArgumentException($"Add --section {section} to use its input options.");
            }
        }

        var selectedSections = sections.Select(section => new CustomEmailSectionDraft(section,
            CustomEmailSections.Fields[section].Where(sectionInputs.ContainsKey)
                .ToDictionary(flag => flag, flag => sectionInputs[flag].ToArray()))).ToArray();
        var draft = new CustomEmailDraft(fields.GetValueOrDefault("--subject")?.Trim(),
            fields.GetValueOrDefault("--body"), fields.GetValueOrDefault("--heading"),
            fields.GetValueOrDefault("--greeting"), to.ToArray(), cc.ToArray(), appearance, selectedSections,
            template, jobs.ToArray(), toAddresses.ToArray(), ccAddresses.ToArray(), schedule);
        CustomEmailDraftService.Validate(draft, requireComplete: export);
        string? output = fields.GetValueOrDefault("--out");
        if (export && !string.Equals(Path.GetExtension(output), ".eml", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Provide --out with an .eml file path.");
        }

        return (draft, output);
    }

    private static DateOnly? ParseDate(Dictionary<string, string> fields, string flag)
    {
        if (!fields.TryGetValue(flag, out string? value))
        {
            return null;
        }

        if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            throw new ArgumentException($"Use YYYY-MM-DD for {flag}.");
        }

        return date;
    }
}
