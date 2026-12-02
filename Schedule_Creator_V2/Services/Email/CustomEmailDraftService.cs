using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Navigation;
using System.IO;

namespace Schedule_Creator_V2.Services.Email;

internal static class CustomEmailDraftService
{
    internal const string TemplateName = "Custom";
    internal static IReadOnlyList<string> AppearanceFlags { get; } = Array.AsReadOnly(
        new[] { "--organization", "--header-label", "--header-subtitle", "--header-image",
            "--signature-closing", "--sender-name", "--sender-title", "--sender-organization", "--sender-email", "--sender-phone",
            "--footer-organization", "--footer-website-label", "--footer-website-url", "--footer-text", "--footer-image" });

    internal static void Validate(CustomEmailDraft draft, bool requireComplete)
    {
        if (draft.To is null || draft.Cc is null || draft.To.Concat(draft.Cc).Any(selector =>
            selector is not { StaffId: > 0, Name: null }
            && (selector is not { StaffId: null } || string.IsNullOrWhiteSpace(selector.Name))))
        {
            throw new ArgumentException("Provide valid staff recipients.");
        }

        if (requireComplete && (string.IsNullOrWhiteSpace(draft.Subject)
            || string.IsNullOrWhiteSpace(draft.Body) || draft.To.Length == 0))
        {
            throw new ArgumentException("A terminal draft requires --subject, --body, and at least one --to or --to-id.");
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

        CustomEmailSections.Validate(draft.Sections ?? [], requireComplete);
    }

    internal static (Staff[] To, Staff[] Cc) ResolveRecipients(CustomEmailDraft draft, IEnumerable<Staff> roster)
    {
        var to = draft.To.Select(selector => selector.Resolve(roster)).DistinctBy(staff => staff.id).ToArray();
        var toIds = to.Select(staff => staff.id).ToHashSet();
        var cc = draft.Cc.Select(selector => selector.Resolve(roster)).DistinctBy(staff => staff.id)
            .Where(staff => !toIds.Contains(staff.id)).ToArray();
        return (to, cc);
    }

    internal static EmailType Apply(EmailType custom, CustomEmailDraft draft)
    {
        custom.inputs.OfType<EmailDetailsInputs>().Single().Subject = draft.Subject ?? string.Empty;
        var header = custom.inputs.OfType<CustomHeaderInputs>().Single();
        string? Appearance(string flag) => draft.Appearance?.GetValueOrDefault(flag);
        header.EmailHeading = draft.Heading ?? draft.Subject ?? string.Empty;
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
            RecipientGreeting = draft.Greeting ?? body.RecipientGreeting,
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
        CustomEmailSections.Apply(custom, draft.Sections ?? []);
        return custom;
    }

    internal static string NormalizeImageArgument(string value)
    {
        string source = value.Trim();
        if (File.Exists(source))
        {
            return Path.GetFullPath(source);
        }

        if (Uri.TryCreate(source, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) && uri.Host.Length > 0)
        {
            return uri.AbsoluteUri;
        }

        throw new ArgumentException("Provide an existing local image file or an HTTP(S) image URL.");
    }
}
