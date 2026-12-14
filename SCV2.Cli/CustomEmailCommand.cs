using System.Configuration;
using System.Globalization;
using System.Net.Mail;
using System.Text.Json;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Models.Records;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;
using Schedule_Creator_V2.Services.Email;

namespace SCV2.Cli;

internal static class CustomEmailCommand
{
    internal static int ListRecipients(string[] options)
    {
        bool json = options.Contains("--json");
        string filter;
        AvailabilityRange? shift = null;
        try
        {
            if (options.Count(option => option == "--json") > 1)
            {
                throw new ArgumentException("Supply --json once.");
            }

            var criteria = options.Where(option => option != "--json").ToArray();
            if (criteria is ["--shift", var range])
            {
                shift = AvailabilityCommand.ParseRange(range);
            }

            filter = criteria switch
            {
                ["--day", var day] => ParseAvailabilityFilter(day, allowNone: false),
                ["--no-availability"] => NavigationProtocol.NoAvailability,
                _ when shift is not null => shift.Day.ToString(),
                _ => throw new ArgumentException("Use --day <weekday>, --shift Friday=14:45-18:15, or --no-availability, optionally with --json.")
            };
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        try
        {
            StaffCommand.ConfigureDatabase();
            DayOfWeek? day = filter == NavigationProtocol.NoAvailability ? null : Enum.Parse<DayOfWeek>(filter);
            var rows = ReadMatchingStaff(filter).Select(staff =>
            {
                var ranges = day is null ? [] : DatabaseRead.ReadAvailByID(staff.id)
                    .Where(range => range.dayOfTheWeek == day).OrderBy(range => range.startTime).ToArray();
                return new
                {
                    staffId = staff.id,
                    name = staff.displayName,
                    email = staff.email,
                    matchesShift = shift is null || ranges.Any(range => range.startTime <= shift.Start && range.endTime >= shift.End),
                    availableTimes = ranges
                        .Select(range => FormattableString.Invariant($"{range.startTime:HH:mm}-{range.endTime:HH:mm}")).ToArray()
                };
            }).Where(row => row.matchesShift)
                .Select(row => new { row.staffId, row.name, row.email, row.availableTimes }).ToArray();
            if (json)
            {
                Console.WriteLine(JsonSerializer.Serialize(rows));
            }
            else
            {
                Console.WriteLine("Staff ID\tName\tEmail\tAvailable times");
                foreach (var row in rows)
                {
                    Console.WriteLine($"{row.staffId}\t{row.name}\t{row.email}\t{string.Join(", ", row.availableTimes)}");
                }
            }

            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException)
        {
            Console.Error.WriteLine($"Could not list email recipients. {ex.Message}");
            return 1;
        }
    }

    private static Staff[] ReadMatchingStaff(string filter) =>
        (filter == NavigationProtocol.NoAvailability
            ? DatabaseRead.ReadStaffWithNoAvail()
            : DatabaseRead.ReadStaffAvailOnDay(Enum.Parse<DayOfWeek>(filter)))
        .DistinctBy(staff => staff.id).OrderBy(staff => staff.displayName, StringComparer.OrdinalIgnoreCase)
        .ThenBy(staff => staff.id).ToArray();

    private static string ParseAvailabilityFilter(string value, bool allowNone = true)
    {
        value = value.Trim();
        if (allowNone && value.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return NavigationProtocol.NoAvailability;
        }

        return NavigationProtocol.AvailableStaffEmailFilters.FirstOrDefault(filter =>
            filter != NavigationProtocol.NoAvailability && filter.Equals(value, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException(allowNone
                ? "Use --to-availability with Monday through Sunday or none."
                : "Use --day with Monday through Sunday.");
    }

    internal static int Send(string template, string[] options) => Export(template, options, launch: "send");

    internal static bool IsLaunchOption(string? option) =>
        option is "--preview" or "--preview-only" or "--outlook" or "--outlook-draft";

    internal static int Export(string template, string[] options, string? launch = null)
    {
        CustomEmailDraft draft;
        string? output;
        string? availability;
        try
        {
            (draft, output) = Parse(template, options, out availability, export: launch is null, launch: launch);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }

        try
        {
            string? path = output is null ? null : Path.GetFullPath(output);
            if (path is not null && File.Exists(path))
            {
                Console.Error.WriteLine($"A file already exists at '{path}'. Choose another --out path.");
                return 1;
            }

            var roster = new List<Schedule_Creator_V2.Models.Staff>();
            if (draft.To.Length > 0 || draft.Cc.Length > 0 || draft.Schedule?.Name is not null
                || draft.TowerBallScores is { Length: > 0 } || availability is not null)
            {
                StaffCommand.ConfigureDatabase();
                roster = EmailStaffService.LoadStaff();
            }

            if (availability is not null)
            {
                var matchingIds = ReadMatchingStaff(availability).Select(staff => staff.id).ToHashSet();
                var selectors = roster.Where(staff => matchingIds.Contains(staff.id))
                    .Select(staff => new RemoveStaffSelection(staff.id, null)).ToArray();
                if (selectors.Length == 0)
                {
                    throw new ArgumentException($"No staff matched the availability filter '{availability}'.");
                }

                draft = draft with { To = [.. draft.To, .. selectors] };
            }

            var (to, cc) = CustomEmailDraftService.ResolveRecipients(draft, roster);
            var custom = BuildEmailType(draft, roster);
            string subject = EmailContentService.BuildSubject(custom);
            string html = EmailContentService.BuildHtmlBody(custom);
            if (launch == "--preview-only")
            {
                Schedule_Creator_V2.EmailPreviewWindow.ShowStandalone(subject, html);
            }
            else if (launch == "--outlook")
            {
                Console.WriteLine(EmlEmailService.CreateAndOpenEmail(to, cc, subject, html));
            }
            else if (launch == "send")
            {
                string mime = EmlEmailService.BuildMessageContent(to, cc, subject, html, unsent: false);
                OutlookDraftService.SendAsync(mime).GetAwaiter().GetResult();
                Console.WriteLine("Microsoft Graph accepted the message for sending.");
            }
            else if (launch == "--outlook-draft")
            {
                string mime = EmlEmailService.BuildDraftContent(to, cc, subject, html);
                OutlookDraftService.SaveAsync(mime).GetAwaiter().GetResult();
                Console.WriteLine("Saved an unsent message to Outlook Drafts.");
            }
            else
            {
                EmlEmailService.SaveNewDraft(path!, to, cc, subject, html);
                Console.WriteLine(path);
            }
            return 0;
        }
        catch (Exception ex) when (ex is SqlException or ConfigurationErrorsException or InvalidOperationException
            or ArgumentException or KeyNotFoundException or IOException or UnauthorizedAccessException
            or Azure.Identity.AuthenticationFailedException or System.Net.Http.HttpRequestException or OperationCanceledException)
        {
            Console.Error.WriteLine($"Could not complete the email action. {ex.Message}");
            return 1;
        }
    }

    internal static async Task<int> OpenMassDraftsAsync(string[] options)
    {
        var recipients = new List<Staff>();
        var draftOptions = new List<string>();
        var addresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? outputDirectory = null;
        string? availability = null;
        int launchRequests = 0;
        try
        {
            string template = CustomEmailDraftService.GetTemplateName(options.FirstOrDefault() ?? "")
                ?? throw new ArgumentException("Choose an email preset listed in SCV2 --help.");

            for (int index = 1; index < options.Length;)
            {
                string option = options[index++];
                if (index == options.Length || options[index].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"Expected a value for '{option}'.");
                }

                string value = options[index++];
                if (option == "--recipient")
                {
                    if (index == options.Length || options[index].StartsWith("--", StringComparison.Ordinal))
                    {
                        throw new ArgumentException("Use --recipient <email> <first-name>.");
                    }

                    string address = value.Trim();
                    string firstName = options[index++].Trim();
                    if (firstName.Length == 0 || firstName.Any(char.IsControl)
                        || address.Any(char.IsControl) || !MailAddress.TryCreate(address, out var parsed)
                        || !string.Equals(address, parsed.Address, StringComparison.OrdinalIgnoreCase)
                        || !addresses.Add(address))
                    {
                        throw new ArgumentException($"Recipient {recipients.Count + 1} needs a first name and a valid, unique email address.");
                    }

                    recipients.Add(new Staff(-1 - recipients.Count, firstName, "", "",
                        Positions.Unknown, address, false, null, null));
                }
                else if (option == "--to-availability")
                {
                    if (availability is not null)
                    {
                        throw new ArgumentException("Supply --to-availability once.");
                    }

                    availability = ParseAvailabilityFilter(value);
                }
                else if (option == "--out-dir")
                {
                    if (outputDirectory is not null || string.IsNullOrWhiteSpace(value))
                    {
                        throw new ArgumentException("Supply one valid --out-dir.");
                    }

                    outputDirectory = Path.GetFullPath(value);
                    if (!Directory.Exists(outputDirectory))
                    {
                        throw new ArgumentException("--out-dir must be an existing folder.");
                    }
                }
                else
                {
                    if (option is "--to" or "--to-id" or "--to-email" or "--cc" or "--cc-id" or "--cc-email" or "--greeting")
                    {
                        throw new ArgumentException("Use --recipient to set addresses and personalized greetings.");
                    }

                    if (template is ("Position Offer" or "Position Rejection") && option is not ("--subject" or "--body" or "--heading"))
                    {
                        throw new ArgumentException($"'{option}' is unsupported for {template}.");
                    }

                    draftOptions.Add(option);
                    draftOptions.Add(value);
                }
            }

            if (recipients.Count == 0 && availability is null)
            {
                throw new ArgumentException("Provide --recipient <email> <first-name> or --to-availability <weekday|none>.");
            }

            // Validate the batch fields using the selected preset.
            var (draft, _) = Parse(template, draftOptions.ToArray(), launch: "--outlook", mass: true);
            if (availability is not null)
            {
                StaffCommand.ConfigureDatabase();
                var matches = ReadMatchingStaff(availability);
                if (matches.Length == 0)
                {
                    throw new InvalidOperationException($"No staff matched the availability filter '{availability}'.");
                }

                foreach (var staff in matches)
                {
                    string address = staff.email.Trim();
                    string firstName = staff.fName.Trim();
                    if (firstName.Length == 0 || firstName.Any(char.IsControl)
                        || address.Any(char.IsControl) || !MailAddress.TryCreate(address, out var parsed)
                        || !string.Equals(address, parsed.Address, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"Staff ID {staff.id} needs a valid email and first name.");
                    }

                    if (addresses.Add(address))
                    {
                        recipients.Add(staff with { email = address, fName = firstName });
                    }
                }
            }

            List<Staff>? roster = null;
            if (draft.Schedule?.Name is not null || draft.TowerBallScores is { Length: > 0 })
            {
                StaffCommand.ConfigureDatabase();
                roster = EmailStaffService.LoadStaff();
            }

            var email = BuildEmailType(draft, roster);
            string subject = EmailContentService.BuildSubject(email);
            var body = email.inputs.OfType<Schedule_Creator_V2.Models.Records.CustomBodyInputs>().Single();
            int bodyIndex = email.inputs.IndexOf(body);

            var drafts = new List<(Staff Recipient, string Html)>(recipients.Count);
            foreach (var recipient in recipients)
            {
                email.inputs[bodyIndex] = body with { RecipientGreeting = $"Hello {recipient.fName}," };
                drafts.Add((recipient, EmailContentService.BuildHtmlBody(email)));
            }

            foreach (var (recipient, html) in drafts)
            {
                string path;
                if (outputDirectory is null)
                {
                    if (launchRequests > 0)
                    {
                        // Match the desktop pacing so Outlook can handle each shell request.
                        await Task.Delay(TimeSpan.FromSeconds(2));
                    }

                    path = EmlEmailService.CreateAndOpenEmail([recipient], [], subject, html);
                    launchRequests++;
                }
                else
                {
                    path = Path.Combine(outputDirectory, $"MassEmail_{Guid.NewGuid():N}.eml");
                    EmlEmailService.SaveNewDraft(path, [recipient], [], subject, html);
                }

                Console.WriteLine(path);
            }

            return 0;
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException
            or System.ComponentModel.Win32Exception or SqlException or ConfigurationErrorsException)
        {
            Console.Error.WriteLine($"Could not complete Mass Email. Outlook open requests issued: {launchRequests}. {ex.Message}");
            return 1;
        }
    }

    private static EmailType BuildEmailType(CustomEmailDraft draft, IEnumerable<Staff>? roster)
    {
        var template = EmailTypeService.CreateEmailTypes().Single(type => type.displayName == draft.Template);
        var email = CustomEmailDraftService.Apply(template, draft, roster);
        return EmailThemeService.FindCustomTheme(draft.Theme) is { } theme
            ? email with { templateFileName = theme.TemplateFileName }
            : email;
    }

    internal static (CustomEmailDraft Draft, string? Output) Parse(string template, string[] options, bool export = false,
        string? launch = null, bool mass = false, bool allowGuiRecipients = false) =>
        Parse(template, options, out _, export, launch, mass, allowGuiRecipients, allowAvailability: false);

    private static (CustomEmailDraft Draft, string? Output) Parse(string template, string[] options,
        out string? availability, bool export = false, string? launch = null, bool mass = false,
        bool allowGuiRecipients = false, bool allowAvailability = true)
    {
        availability = null;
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
        var massRecipients = new List<MassEmailRecipientPrefill>();
        var scores = new List<TowerBallScoreDraft>();
        bool? expandSections = null;
        bool? openInMassMode = null;
        string? availabilityFilter = null;
        for (int i = 0; i < options.Length;)
        {
            string option = options[i++];
            if (allowGuiRecipients && option is ("--expand-all" or "--collapse-all"))
            {
                if (expandSections.HasValue)
                {
                    throw new ArgumentException("Supply --expand-all or --collapse-all once.");
                }

                expandSections = option == "--expand-all";
                continue;
            }

            if (allowGuiRecipients && option == "--no-availability")
            {
                if (availabilityFilter is not null)
                {
                    throw new ArgumentException("Choose one composer availability filter.");
                }

                availabilityFilter = NavigationProtocol.NoAvailability;
                continue;
            }

            if (option == "--headerimg")
            {
                option = "--header-image";
            }
            if (i >= options.Length || string.IsNullOrWhiteSpace(options[i]))
            {
                throw new ArgumentException($"Expected a value for '{option}'.");
            }

            string value = options[i++];
            if (allowGuiRecipients && option == "--recipient-mode")
            {
                if (openInMassMode.HasValue || value is not ("staff" or "mass"))
                {
                    throw new ArgumentException("Supply --recipient-mode staff or --recipient-mode mass once.");
                }

                openInMassMode = value == "mass";
            }
            else if (allowGuiRecipients && option == "--day")
            {
                if (availabilityFilter is not null)
                {
                    throw new ArgumentException("Choose one composer availability filter.");
                }

                availabilityFilter = ParseAvailabilityFilter(value, allowNone: false);
            }
            else if (option == "--recipient" && allowGuiRecipients)
            {
                if (i >= options.Length || options[i].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException("Use --recipient <email> <first-name>.");
                }

                massRecipients.Add(new MassEmailRecipientPrefill(value.Trim(), options[i++].Trim()));
            }
            else if (option == "--to-availability" && allowAvailability
                && (export || launch is "send" or "--outlook" or "--outlook-draft"))
            {
                if (availability is not null)
                {
                    throw new ArgumentException("Supply --to-availability once.");
                }

                availability = ParseAvailabilityFilter(value);
            }
            else if (option == "--job" && interviewOffer)
            {
                jobs.Add(value.Trim());
            }
            else if (option == "--score" && template == CustomEmailDraftService.TowerBallTemplate)
            {
                var parts = value.Split('=', 2);
                if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int staffId)
                    || staffId <= 0 || string.IsNullOrWhiteSpace(parts[1]))
                {
                    throw new ArgumentException("Use --score <staff-id>=<score> with a positive staff ID and a score.");
                }

                scores.Add(new TowerBallScoreDraft(staffId, parts[1].Trim()));
            }
            else if ((option is "--to-email" or "--cc-email") && (interviewOffer || launch == "send"))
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
            else if ((option is not ("--subject" or "--body" or "--heading" or "--greeting" or "--theme")
                && !(scheduleAnnouncement && option is ("--schedule" or "--start-date" or "--end-date"))
                && !(template == CustomEmailDraftService.SecretSantaReminderTemplate && option == "--event-time")
                && !(export && option == "--out")) || !fields.TryAdd(option, value))
            {
                throw new ArgumentException($"Invalid or repeated option '{option}'. Run SCV2 --help for usage.");
            }
        }

        if (template == CustomEmailDraftService.AnnouncementsTemplate)
        {
            sections.Add("announcements");
        }

        if (CustomEmailDraftService.GetBuiltInSection(template) is { } builtInSection
            && CustomEmailSections.Fields[builtInSection].Any(sectionInputs.ContainsKey))
        {
            sections.Add(builtInSection);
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

        if (openInMassMode == false && massRecipients.Count > 0)
        {
            throw new ArgumentException("Use --recipient-mode mass with --recipient.");
        }

        var selectedSections = sections.Select(section => new CustomEmailSectionDraft(section,
            CustomEmailSections.Fields[section].Where(sectionInputs.ContainsKey)
                .ToDictionary(flag => flag, flag => sectionInputs[flag].ToArray()))).ToArray();
        var draft = new CustomEmailDraft(fields.GetValueOrDefault("--subject")?.Trim(),
            fields.GetValueOrDefault("--body"), fields.GetValueOrDefault("--heading"),
            fields.GetValueOrDefault("--greeting"), to.ToArray(), cc.ToArray(), appearance, selectedSections,
            template, jobs.ToArray(), toAddresses.ToArray(), ccAddresses.ToArray(), schedule,
            OpenPreview: launch == "--preview", MassRecipients: massRecipients.Count > 0 ? massRecipients.ToArray() : null,
            TowerBallScores: scores.Count > 0 ? scores.ToArray() : null,
            SecretSantaEventTime: fields.GetValueOrDefault("--event-time")?.Trim(),
            OpenInMassMode: openInMassMode == true, ExpandSections: expandSections, AvailabilityFilter: availabilityFilter,
            Theme: fields.GetValueOrDefault("--theme")?.Trim());
        CustomEmailDraftService.Validate(draft, requireComplete: export || launch is not null,
            requireRecipient: availability is null && !mass && (export || launch is "--outlook" or "--outlook-draft" or "send"),
            allowDirectAddresses: launch == "send");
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
