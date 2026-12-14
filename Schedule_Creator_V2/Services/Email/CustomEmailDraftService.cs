using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Scheduling;
using System.IO;
using System.Net.Mail;

namespace Schedule_Creator_V2.Services.Email;

internal static class CustomEmailDraftService
{
    internal const string TemplateName = "Custom";
    internal const string InterviewOfferTemplate = "Interview Offer";
    internal const string AnnouncementsTemplate = "Announcements";
    internal const string ScheduleAnnouncementTemplate = "Schedule Announcement";
    internal const string SecretSantaReminderTemplate = "Secret Santa Reminder";
    internal const string TowerBallTemplate = "Tower Ball Score Update";
    private const string WelcomeTemplate = "(No Request) Welcome to the Climbing Tower Team";

    private static readonly Dictionary<string, string> Templates = new(StringComparer.Ordinal)
    {
        ["custom"] = TemplateName,
        ["interview-offer"] = InterviewOfferTemplate,
        ["position-offer"] = "Position Offer",
        ["position-rejection"] = "Position Rejection",
        ["welcome-to-the-climbing-tower-team"] = WelcomeTemplate,
        ["secret-santa-reminder"] = SecretSantaReminderTemplate,
        ["announcements"] = AnnouncementsTemplate,
        ["tower-ball-score-update"] = TowerBallTemplate,
        ["next-semester-availability"] = "Next Semester Availability",
        ["schedule-announcement"] = ScheduleAnnouncementTemplate,
        ["lets-glow-schedule"] = "Let's Glow Schedule",
        ["lets-glow-announcements"] = "Let's Glow Announcements",
        ["lets-glow-requests"] = "Let's Glow Requests",
        ["tower-of-power-schedule"] = "Tower of Power Schedule",
        ["tower-of-power-announcements"] = "Tower of Power Announcements",
        ["tower-of-power-requests"] = "Tower of Power Requests"
    };

    internal static IEnumerable<string> TemplateAliases => Templates.Keys;

    internal static string? GetTemplateName(string key) => Templates.GetValueOrDefault(key);

    internal static string? GetBuiltInSection(string template) => template switch
    {
        "Let's Glow Schedule" or "Tower of Power Schedule" => "image",
        "Let's Glow Announcements" or "Tower of Power Announcements" => "announcements",
        "Next Semester Availability" or "Let's Glow Requests" or "Tower of Power Requests" => "request",
        _ => null
    };

    internal static IReadOnlyList<string> AppearanceFlags { get; } = Array.AsReadOnly(
        new[] { "--organization", "--header-label", "--header-subtitle", "--header-image",
            "--signature-closing", "--sender-name", "--sender-title", "--sender-organization", "--sender-email", "--sender-phone",
            "--footer-organization", "--footer-website-label", "--footer-website-url", "--footer-text", "--footer-image" });

    internal static void Validate(CustomEmailDraft draft, bool requireComplete, bool requireRecipient = true,
        bool allowDirectAddresses = false)
    {
        if (draft.To is null || draft.Cc is null || draft.To.Concat(draft.Cc).Any(selector =>
            selector is not { StaffId: > 0, Name: null }
            && (selector is not { StaffId: null } || string.IsNullOrWhiteSpace(selector.Name))))
        {
            throw new ArgumentException("Provide valid staff recipients.");
        }

        if (!Templates.ContainsValue(draft.Template))
        {
            throw new ArgumentException("Unknown email draft preset.");
        }

        if (draft.Theme is not null)
        {
            if (draft.Template != TemplateName)
            {
                throw new ArgumentException("--theme applies to the Custom preset.");
            }

            if (EmailThemeService.FindCustomTheme(draft.Theme) is null)
            {
                throw new ArgumentException("Choose a theme: " +
                    string.Join(", ", EmailThemeService.CustomThemes.Select(theme => theme.Key)) + ".");
            }
        }

        bool interview = draft.Template == InterviewOfferTemplate;
        if ((interview || draft.Template is ("Position Offer" or "Position Rejection"))
            && draft.Sections is { Length: > 0 })
        {
            throw new ArgumentException("This hiring preset uses its built-in sections.");
        }

        if (draft.AvailabilityFilter is { } filter && !NavigationProtocol.AvailableStaffEmailFilters.Contains(filter))
        {
            throw new ArgumentException("Invalid composer availability filter.");
        }

        if (draft.OpenInMassMode || draft.MassRecipients is { Length: > 0 })
        {
            if (draft.OpenPreview || draft.To.Length != 0 || draft.Cc.Length != 0
                || draft.ToAddresses is { Length: > 0 } || draft.CcAddresses is { Length: > 0 }
                || draft.Greeting is not null)
            {
                throw new ArgumentException("Mass Email recipients supply their own addresses and greetings.");
            }

            var addresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var recipient in draft.MassRecipients ?? [])
            {
                if (recipient is null || string.IsNullOrWhiteSpace(recipient.FirstName) || recipient.FirstName.Any(char.IsControl)
                    || string.IsNullOrWhiteSpace(recipient.Email) || recipient.Email.Any(char.IsControl)
                    || !MailAddress.TryCreate(recipient.Email, out var parsed)
                    || !string.Equals(recipient.Email, parsed.Address, StringComparison.OrdinalIgnoreCase)
                    || !addresses.Add(recipient.Email))
                {
                    throw new ArgumentException("Each Mass Email recipient needs a first name and a valid, unique email address.");
                }
            }
        }

        if (requireComplete && requireRecipient && draft.To.Length == 0 && (draft.ToAddresses?.Length ?? 0) == 0)
        {
            throw new ArgumentException("Provide at least one To recipient.");
        }

        if (requireComplete && draft.Template == TemplateName
            && (string.IsNullOrWhiteSpace(draft.Subject) || string.IsNullOrWhiteSpace(draft.Body)))
        {
            throw new ArgumentException("A Custom terminal draft requires --subject and --body.");
        }

        if (draft.Subject?.IndexOfAny(['\r', '\n', '\0']) >= 0)
        {
            throw new ArgumentException("The subject must fit on a single line.");
        }

        if (draft.Body?.TrimStart().StartsWith("[[RICH_TEXT_HTML]]", StringComparison.Ordinal) == true
            || draft.Appearance?.Values.Any(value => value?.TrimStart().StartsWith("[[RICH_TEXT_HTML]]", StringComparison.Ordinal) == true) == true)
        {
            throw new ArgumentException("Provide draft text as plain text.");
        }

        if (draft.Appearance?.Any(field => !AppearanceFlags.Contains(field.Key) || field.Value is null) == true)
        {
            throw new ArgumentException("Unknown Custom Email appearance option.");
        }

        CustomEmailSections.Validate(draft.Sections ?? [], requireComplete && draft.Template == TemplateName);
        string? builtInSection = GetBuiltInSection(draft.Template);
        if ((builtInSection is not null || draft.Template == WelcomeTemplate)
            && draft.Sections?.Any(section => section.Name != builtInSection) == true)
        {
            throw new ArgumentException(builtInSection is null
                ? "This preset has no configurable sections."
                : $"This preset accepts only its built-in {builtInSection} section.");
        }

        if (draft.Template != TemplateName
            && draft.Appearance?.Keys.Any(flag => flag.StartsWith("--footer-", StringComparison.Ordinal)) == true)
        {
            throw new ArgumentException("This preset uses its built-in footer.");
        }

        if (interview && draft.Jobs is { Length: > 0 } jobs && InterviewJobCatalog.Resolve(jobs).Count != jobs.Length)
        {
            throw new ArgumentException("Provide distinct, valid job titles. Run SCV2 --help to see the available positions.");
        }
        if (!interview && (draft.Jobs is { Length: > 0 }
            || (!allowDirectAddresses && (draft.ToAddresses is { Length: > 0 } || draft.CcAddresses is { Length: > 0 }))))
        {
            throw new ArgumentException("Job and direct email address options apply to Interview Offer.");
        }
        if (interview || allowDirectAddresses)
        {
            foreach (string address in (draft.ToAddresses ?? []).Concat(draft.CcAddresses ?? []))
            {
                if (string.IsNullOrWhiteSpace(address) || address.IndexOfAny(['\r', '\n', '\0']) >= 0
                    || !MailAddress.TryCreate(address, out var parsed) || !string.Equals(address, parsed.Address, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException("Provide a valid email address for --to-email or --cc-email.");
                }
            }
        }

        if (draft.Template == AnnouncementsTemplate)
        {
            if (draft.Sections?.Any(section => section.Name != "announcements") == true)
            {
                throw new ArgumentException("The Announcements preset accepts only its built-in announcements section.");
            }

            if (requireComplete && (string.IsNullOrWhiteSpace(draft.Subject)
                || draft.Sections?.Any(section => section.Inputs.ContainsKey("--announcement")) != true))
            {
                throw new ArgumentException("An Announcements terminal draft requires --subject and at least one --announcement.");
            }
        }

        if (draft.Template == ScheduleAnnouncementTemplate)
        {
            ValidateScheduleAnnouncement(draft, requireComplete);
        }
        else if (draft.Schedule is not null)
        {
            throw new ArgumentException("Schedule options apply to Schedule Announcement.");
        }

        if (draft.Template == SecretSantaReminderTemplate)
        {
            if (draft.Sections is { Length: > 0 })
            {
                throw new ArgumentException("Secret Santa Reminder uses its built-in sections.");
            }

            if ((requireComplete || draft.SecretSantaEventTime is not null)
                && (string.IsNullOrWhiteSpace(draft.SecretSantaEventTime)
                    || draft.SecretSantaEventTime.Any(char.IsControl)))
            {
                throw new ArgumentException("Provide --event-time as a single line, such as 'December 12, 6–8 PM'.");
            }
        }
        else if (draft.SecretSantaEventTime is not null)
        {
            throw new ArgumentException("Event time applies to Secret Santa Reminder.");
        }

        if (draft.Template == TowerBallTemplate)
        {
            if (draft.Sections is { Length: > 0 })
            {
                throw new ArgumentException("Tower Ball Score Update uses its built-in scores section.");
            }

            var scores = draft.TowerBallScores ?? [];
            if (requireComplete && scores.Length == 0)
            {
                throw new ArgumentException("Provide at least one --score <staff-id>=<score>.");
            }

            if (scores.Any(score => score is not { StaffId: > 0 } || string.IsNullOrWhiteSpace(score.Score)
                || score.Score.Contains('\0')) || scores.Select(score => score.StaffId).Distinct().Count() != scores.Length)
            {
                throw new ArgumentException("Provide one nonempty score per distinct staff ID.");
            }
        }
        else if (draft.TowerBallScores is not null)
        {
            throw new ArgumentException("Score options apply to Tower Ball Score Update.");
        }
    }

    private static void ValidateScheduleAnnouncement(CustomEmailDraft draft, bool requireComplete)
    {
        var schedule = draft.Schedule;
        if (schedule?.Name is { } name)
        {
            ScheduleService.ValidateScheduleName(name);
        }

        if ((schedule?.StartDate is null) != (schedule?.EndDate is null) || schedule?.StartDate > schedule?.EndDate)
        {
            throw new ArgumentException("Provide both --start-date and --end-date in chronological order.");
        }

        if (draft.Sections?.Any(section => section.Name is not ("image" or "request")) == true)
        {
            throw new ArgumentException("Schedule Announcement accepts its built-in image and request fields.");
        }

        bool hasImageSource = draft.Sections?.Any(section => section.Inputs.ContainsKey("--image-source")) == true;
        if (schedule?.Name is not null && hasImageSource)
        {
            throw new ArgumentException("Use either --schedule or --image-source for the schedule image.");
        }

        if (requireComplete && schedule?.Name is null
            && (!hasImageSource || string.IsNullOrWhiteSpace(draft.Subject)))
        {
            throw new ArgumentException("Provide --schedule, or both --image-source and --subject.");
        }
    }

    internal static (Staff[] To, Staff[] Cc) ResolveRecipients(CustomEmailDraft draft, IEnumerable<Staff> roster)
    {
        var addressRecipients = new Dictionary<string, Staff>(StringComparer.OrdinalIgnoreCase);
        Staff ResolveAddress(string address)
        {
            if (!addressRecipients.TryGetValue(address, out var recipient))
            {
                recipient = roster.FirstOrDefault(staff => string.Equals(staff.email?.Trim(), address, StringComparison.OrdinalIgnoreCase))
                    ?? new Staff(-1 - addressRecipients.Count, address, "", "", Positions.Unknown, address, false, null, null);
                addressRecipients.Add(address, recipient);
            }

            return recipient;
        }

        var to = draft.To.Select(selector => selector.Resolve(roster)).Concat((draft.ToAddresses ?? []).Select(ResolveAddress))
            .DistinctBy(staff => staff.id).ToArray();
        var toIds = to.Select(staff => staff.id).ToHashSet();
        var cc = draft.Cc.Select(selector => selector.Resolve(roster)).Concat((draft.CcAddresses ?? []).Select(ResolveAddress))
            .DistinctBy(staff => staff.id).Where(staff => !toIds.Contains(staff.id)).ToArray();
        return (to, cc);
    }

    internal static EmailType Apply(EmailType custom, CustomEmailDraft draft, IEnumerable<Staff>? roster = null)
    {
        bool interview = draft.Template == InterviewOfferTemplate;
        var details = custom.inputs.OfType<EmailDetailsInputs>().Single();
        details.Subject = draft.Subject ?? details.Subject;
        var header = custom.inputs.OfType<CustomHeaderInputs>().Single();
        string? Appearance(string flag) => draft.Appearance?.GetValueOrDefault(flag);
        header.EmailHeading = draft.Heading ?? (draft.Template is InterviewOfferTemplate or ScheduleAnnouncementTemplate or TowerBallTemplate
            ? header.EmailHeading : draft.Subject ?? header.EmailHeading);
        header.OrganizationName = Appearance("--organization") ?? header.OrganizationName;
        header.HeaderLabel = Appearance("--header-label") ?? header.HeaderLabel;
        header.HeaderSubtitle = Appearance("--header-subtitle") ?? header.HeaderSubtitle;
        if (Appearance("--header-image") is { } headerImage)
        {
            header.HeaderImageUrl = EmailContentService.ResolveImageSource(headerImage);
        }

        int bodyIndex = custom.inputs.FindIndex(input => input is CustomBodyInputs);
        var body = (CustomBodyInputs)custom.inputs[bodyIndex];
        custom.inputs[bodyIndex] = body with
        {
            RecipientGreeting = draft.Greeting ?? (draft.Template == WelcomeTemplate ? "Hello," : body.RecipientGreeting),
            EmailBody = draft.Body ?? body.EmailBody
        };

        int signatureIndex = custom.inputs.FindIndex(input => input is CustomSignatureInputs);
        var signature = (CustomSignatureInputs)custom.inputs[signatureIndex];
        custom.inputs[signatureIndex] = signature with
        {
            SignatureClosing = Appearance("--signature-closing") ?? signature.SignatureClosing,
            SenderName = Appearance("--sender-name") ?? signature.SenderName,
            SenderTitle = Appearance("--sender-title") ?? signature.SenderTitle,
            SenderOrganization = Appearance("--sender-organization") ?? signature.SenderOrganization,
            SenderEmail = Appearance("--sender-email") ?? signature.SenderEmail,
            SenderPhone = Appearance("--sender-phone") ?? signature.SenderPhone
        };

        int footerIndex = custom.inputs.FindIndex(input => input is CustomFooterInputs);
        if (interview && draft.Jobs is { Length: > 0 })
        {
            var selected = custom.inputs.OfType<InterviewJobSelectionInputs>().Single().SelectedJobs;
            selected.Clear();
            selected.AddRange(InterviewJobCatalog.Resolve(draft.Jobs).Select(job => job.Title));
        }

        if (draft.Template == AnnouncementsTemplate && draft.Sections is [var section])
        {
            int announcementIndex = custom.inputs.FindIndex(input => input is CustomAnnouncementsInputs);
            custom.inputs[announcementIndex] = CustomEmailSections.ApplyAnnouncements(
                (CustomAnnouncementsInputs)custom.inputs[announcementIndex], section);
        }

        string? builtInSection = GetBuiltInSection(draft.Template);
        if (builtInSection is not null && draft.Sections is [var builtInDraft])
        {
            CustomEmailSections.ApplyBuiltIn(custom, builtInDraft);
        }

        if (draft.Template == ScheduleAnnouncementTemplate)
        {
            ApplyScheduleAnnouncement(custom, draft, details, header);
        }

        if (draft.Template == SecretSantaReminderTemplate && draft.SecretSantaEventTime is { } eventTime)
        {
            int index = custom.inputs.FindIndex(input => input is CustomRemindersInputs);
            var reminders = (CustomRemindersInputs)custom.inputs[index];
            custom.inputs[index] = reminders with
            {
                RemindersList = reminders.RemindersList.Select(reminder => reminder.Replace(
                    "[start time] to [end time]", eventTime, StringComparison.Ordinal)).ToList()
            };
        }

        if (draft.TowerBallScores is { Length: > 0 } scores)
        {
            var staffById = (roster ?? []).ToDictionary(staff => staff.id);
            var entries = custom.inputs.OfType<TowerBallScoreInputs>().Single().Entries;
            for (int order = 0; order < scores.Length; order++)
            {
                var score = scores[order];
                if (!staffById.TryGetValue(score.StaffId, out var staff))
                {
                    throw new KeyNotFoundException($"No staff member found for score staff ID {score.StaffId}.");
                }

                entries[score.StaffId] = new TowerBallScoreEntry(staff.displayName)
                {
                    Included = true,
                    DisplayOrder = order,
                    Score = score.Score
                };
            }
        }

        if (footerIndex < 0)
        {
            return custom;
        }

        var footer = (CustomFooterInputs)custom.inputs[footerIndex];
        custom.inputs[footerIndex] = footer with
        {
            FooterOrganization = Appearance("--footer-organization") ?? footer.FooterOrganization,
            FooterWebsiteLink = Appearance("--footer-website-label") ?? footer.FooterWebsiteLink,
            FooterWebsiteUrl = Appearance("--footer-website-url") ?? footer.FooterWebsiteUrl,
            FooterText = Appearance("--footer-text") ?? footer.FooterText,
            FooterLogoSource = Appearance("--footer-image") is { } logoImage
                ? EmailContentService.ResolveImageSource(logoImage) : footer.FooterLogoSource
        };
        if (builtInSection is null)
        {
            CustomEmailSections.Apply(custom, draft.Sections ?? []);
        }
        return custom;
    }

    private static void ApplyScheduleAnnouncement(EmailType template, CustomEmailDraft draft,
        EmailDetailsInputs details, CustomHeaderInputs header)
    {
        int imageIndex = template.inputs.FindIndex(input => input is CustomImageInputs);
        var image = (CustomImageInputs)template.inputs[imageIndex];
        foreach (var section in draft.Sections ?? [])
        {
            if (section.Name == "image")
            {
                image = CustomEmailSections.ApplyImage(image, section);
            }
            else
            {
                int index = template.inputs.FindIndex(input => input is CustomRequestInputs);
                template.inputs[index] = CustomEmailSections.ApplyRequest((CustomRequestInputs)template.inputs[index], section);
            }
        }

        if (draft.Schedule is { Name: { } requestedName })
        {
            string name = ScheduleService.ResolveScheduleName(requestedName, ScheduleService.GetScheduleNames());
            byte[] png = ScheduleImageExportService.RenderSavedSchedulePng(name);
            image = image with
            {
                ImageSource = $"data:image/png;base64,{Convert.ToBase64String(png)}",
                ImageAltText = string.IsNullOrWhiteSpace(image.ImageAltText) ? name : image.ImageAltText
            };
            if (draft.Subject is null)
            {
                details.Subject = details.Subject.Replace("[SCHEDULE NAME]", name, StringComparison.Ordinal);
            }
        }

        if (draft.Schedule is { StartDate: { } start, EndDate: { } end }
            && draft.Appearance?.ContainsKey("--header-subtitle") != true)
        {
            header.HeaderSubtitle = FormattableString.Invariant($"{start:MMM d, yyyy} through {end:MMM d, yyyy}");
        }

        template.inputs[imageIndex] = image;
    }

    internal static string NormalizeImageArgument(string value)
    {
        string source = value.Trim();
        if (LocalEmailImage.TryGetPath(source, out string path))
        {
            return path;
        }

        if (Uri.TryCreate(source, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0)
        {
            return uri.AbsoluteUri;
        }

        throw new ArgumentException("Provide an existing local image file or an HTTPS image URL.");
    }
}
