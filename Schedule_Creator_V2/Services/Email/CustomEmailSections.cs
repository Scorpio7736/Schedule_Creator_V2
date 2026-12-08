using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Navigation;

namespace Schedule_Creator_V2.Services.Email;

internal static class CustomEmailSections
{
    internal static IReadOnlyDictionary<string, string[]> Fields { get; } =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["image"] = ["--image-source", "--image-alt-text"],
            ["announcements"] = ["--announcements-label", "--announcements-intro", "--announcement"],
            ["request"] = ["--request-label", "--request-title", "--request-body", "--request-button", "--request-link"],
            ["attachments"] = ["--attachments-label", "--attachments-intro", "--attachment"]
        };

    internal static bool CanRepeat(string option) => option is "--announcement" or "--attachment";

    internal static void Validate(CustomEmailSectionDraft[] sections, bool requireComplete)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in sections)
        {
            if (section is null || section.Name is null || !Fields.TryGetValue(section.Name, out var fields)
                || !seen.Add(section.Name) || section.Inputs is null)
            {
                throw new ArgumentException("Add each Custom Email section at most once. Available sections: image, announcements, request, attachments.");
            }

            foreach (var (flag, values) in section.Inputs)
            {
                if (!fields.Contains(flag) || values is not { Length: > 0 }
                    || (!CanRepeat(flag) && values.Length != 1)
                    || values.Any(value => string.IsNullOrWhiteSpace(value)
                        || value.TrimStart().StartsWith("[[RICH_TEXT_HTML]]", StringComparison.Ordinal)))
                {
                    throw new ArgumentException($"Invalid value for '{flag}' in the {section.Name} section.");
                }
            }

            if (requireComplete && section.Name == "image" && !section.Inputs.ContainsKey("--image-source"))
            {
                throw new ArgumentException("Supply --image-source when exporting an Image section.");
            }

            if (requireComplete && section.Name == "request"
                && section.Inputs.ContainsKey("--request-button") != section.Inputs.ContainsKey("--request-link"))
            {
                throw new ArgumentException("A request button requires both --request-button and --request-link.");
            }
        }
    }

    internal static void Apply(EmailType custom, CustomEmailSectionDraft[] sections)
    {
        foreach (var section in sections)
        {
            var option = EmailSectionService.GetAvailableSections(custom).Single(item =>
                string.Equals(item.DisplayName, section.Name, StringComparison.OrdinalIgnoreCase));
            EmailSectionService.AddSection(custom, option);
            int index = custom.inputs.FindIndex(input => option.InputType.IsInstanceOfType(input));
            ApplyFields(custom, index, section);
        }
    }

    internal static void ApplyBuiltIn(EmailType email, CustomEmailSectionDraft section)
    {
        var active = EmailSectionService.GetRemovableSections(email).Single(item =>
            string.Equals(item.DisplayName, section.Name, StringComparison.OrdinalIgnoreCase));
        ApplyFields(email, email.inputs.IndexOf(active.Input), section);
    }

    private static void ApplyFields(EmailType email, int index, CustomEmailSectionDraft section)
    {
        string? Value(string flag) => section.Inputs.GetValueOrDefault(flag)?[0];
        email.inputs[index] = email.inputs[index] switch
        {
            CustomImageInputs image => ApplyImage(image, section),
            CustomAnnouncementsInputs announcements => ApplyAnnouncements(announcements, section),
            CustomRequestInputs request => ApplyRequest(request, section),
            CustomAttachmentsInputs attachments => attachments with
            {
                AttachmentsLabel = Value("--attachments-label") ?? attachments.AttachmentsLabel,
                AttachmentsIntro = Value("--attachments-intro") ?? attachments.AttachmentsIntro,
                AttachmentsList = section.Inputs.GetValueOrDefault("--attachment")?.ToList() ?? attachments.AttachmentsList
            },
            _ => throw new InvalidOperationException($"Unsupported section '{section.Name}'.")
        };
    }

    internal static CustomImageInputs ApplyImage(CustomImageInputs image, CustomEmailSectionDraft section) => image with
    {
        ImageSource = section.Inputs.GetValueOrDefault("--image-source")?[0] ?? image.ImageSource,
        ImageAltText = section.Inputs.GetValueOrDefault("--image-alt-text")?[0] ?? image.ImageAltText
    };

    internal static CustomRequestInputs ApplyRequest(CustomRequestInputs request, CustomEmailSectionDraft section) => request with
    {
        RequestLabel = section.Inputs.GetValueOrDefault("--request-label")?[0] ?? request.RequestLabel,
        RequestTitle = section.Inputs.GetValueOrDefault("--request-title")?[0] ?? request.RequestTitle,
        RequestBody = section.Inputs.GetValueOrDefault("--request-body")?[0] ?? request.RequestBody,
        RequestButton = section.Inputs.GetValueOrDefault("--request-button")?[0] ?? request.RequestButton,
        RequestLink = section.Inputs.GetValueOrDefault("--request-link")?[0] ?? request.RequestLink
    };

    internal static CustomAnnouncementsInputs ApplyAnnouncements(
        CustomAnnouncementsInputs announcements, CustomEmailSectionDraft section) => announcements with
        {
            AnnouncementsLabel = section.Inputs.GetValueOrDefault("--announcements-label")?[0] ?? announcements.AnnouncementsLabel,
            AnnouncementsIntro = section.Inputs.GetValueOrDefault("--announcements-intro")?[0] ?? announcements.AnnouncementsIntro,
            AnnouncementsList = section.Inputs.GetValueOrDefault("--announcement")?.ToList() ?? announcements.AnnouncementsList
        };
}
