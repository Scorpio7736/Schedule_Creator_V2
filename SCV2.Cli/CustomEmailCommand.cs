using System.Configuration;
using System.Globalization;
using System.Net.Mail;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using Microsoft.Data.SqlClient;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Email;

namespace SCV2.Cli;

internal static class CustomEmailCommand
{
    internal static int Send(string template, string[] options) => Export(template, options, launch: "send");

    internal static bool IsLaunchOption(string? option) =>
        option is "--preview" or "--preview-only" or "--outlook" or "--outlook-draft";

    internal static int Export(string template, string[] options, string? launch = null)
    {
        CustomEmailDraft draft;
        string? output;
        try
        {
            (draft, output) = Parse(template, options, export: launch is null, launch: launch);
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
                || draft.TowerBallScores is { Length: > 0 })
            {
                StaffCommand.ConfigureDatabase();
                roster = EmailStaffService.LoadStaff();
            }

            var (to, cc) = CustomEmailDraftService.ResolveRecipients(draft, roster);
            var custom = EmailTypeService.CreateEmailTypes().Single(type => type.displayName == draft.Template);
            CustomEmailDraftService.Apply(custom, draft, roster);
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
        int launchRequests = 0;
        try
        {
            string template = options.FirstOrDefault() switch
            {
                "custom" => CustomEmailDraftService.TemplateName,
                "interview-offer" => CustomEmailDraftService.InterviewOfferTemplate,
                "position-offer" => "Position Offer",
                "position-rejection" => "Position Rejection",
                _ => throw new ArgumentException("Choose custom, interview-offer, position-offer, or position-rejection.")
            };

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

            if (recipients.Count == 0)
            {
                throw new ArgumentException("Provide at least one --recipient <email> <first-name>.");
            }

            // Validate the batch fields using the selected preset.
            var (draft, _) = Parse(template, draftOptions.ToArray(), launch: "--outlook", mass: true);
            var email = EmailTypeService.CreateEmailTypes().Single(type => type.displayName == template);
            CustomEmailDraftService.Apply(email, draft with { Template = template });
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
            or System.ComponentModel.Win32Exception)
        {
            Console.Error.WriteLine($"Could not complete Mass Email. Outlook open requests issued: {launchRequests}. {ex.Message}");
            return 1;
        }
    }

    internal static (CustomEmailDraft Draft, string? Output) Parse(string template, string[] options, bool export = false,
        string? launch = null, bool mass = false, bool allowGuiRecipients = false)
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
        var massRecipients = new List<MassEmailRecipientPrefill>();
        var scores = new List<TowerBallScoreDraft>();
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
            if (option == "--recipient" && allowGuiRecipients)
            {
                if (i + 2 >= options.Length || options[i + 2].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException("Use --recipient <email> <first-name>.");
                }

                massRecipients.Add(new MassEmailRecipientPrefill(value.Trim(), options[i + 2].Trim()));
                i++;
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
            else if ((option is not ("--subject" or "--body" or "--heading" or "--greeting")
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

        var selectedSections = sections.Select(section => new CustomEmailSectionDraft(section,
            CustomEmailSections.Fields[section].Where(sectionInputs.ContainsKey)
                .ToDictionary(flag => flag, flag => sectionInputs[flag].ToArray()))).ToArray();
        var draft = new CustomEmailDraft(fields.GetValueOrDefault("--subject")?.Trim(),
            fields.GetValueOrDefault("--body"), fields.GetValueOrDefault("--heading"),
            fields.GetValueOrDefault("--greeting"), to.ToArray(), cc.ToArray(), appearance, selectedSections,
            template, jobs.ToArray(), toAddresses.ToArray(), ccAddresses.ToArray(), schedule,
            OpenPreview: launch == "--preview", MassRecipients: massRecipients.Count > 0 ? massRecipients.ToArray() : null,
            TowerBallScores: scores.Count > 0 ? scores.ToArray() : null,
            SecretSantaEventTime: fields.GetValueOrDefault("--event-time")?.Trim());
        CustomEmailDraftService.Validate(draft, requireComplete: export || launch is not null,
            requireRecipient: !mass && (export || launch is "--outlook" or "--outlook-draft" or "send"),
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
