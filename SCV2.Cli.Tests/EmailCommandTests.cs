using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Email;

namespace SCV2.Cli.Tests;

public sealed class SecretSantaReminderCommandTests
{
    [Fact]
    public void DraftRendersTheEventTimeInTheExistingReminder()
    {
        var template = CustomEmailDraftService.GetTemplateName("secret-santa-reminder");
        Assert.Equal("Secret Santa Reminder", template);
        var (draft, output) = CustomEmailCommand.Parse(template!,
            ["--to-id", "12", "--event-time", "December 12, 6 to 8 PM", "--out", "reminder.eml"], export: true);
        var email = EmailTypeService.CreateEmailTypes().Single(type => type.displayName == template);
        CustomEmailDraftService.Apply(email, draft);

        string html = EmailContentService.BuildHtmlBody(email);
        Assert.Equal("reminder.eml", output);
        Assert.Contains("December 12, 6 to 8 PM", html);
        Assert.Contains("staff potluck", html);
        Assert.DoesNotContain("[start time]", html);
    }

    [Fact]
    public void DirectExportRequiresAnEventTime()
    {
        var error = Assert.Throws<ArgumentException>(() => CustomEmailCommand.Parse(
            CustomEmailDraftService.SecretSantaReminderTemplate,
            ["--to-id", "12", "--out", "reminder.eml"], export: true));
        Assert.Contains("--event-time", error.Message);
    }
}

public sealed class EmailCommandTests
{
    [Fact]
    public void EveryDesktopEmailTypeHasOneCliAlias()
    {
        var expected = EmailTypeService.CreateEmailTypes().Select(type => type.displayName).Order();
        var actual = CustomEmailDraftService.TemplateAliases.Select(CustomEmailDraftService.GetTemplateName).Order();
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("welcome-to-the-climbing-tower-team", "--greeting", "Hello Taylor,", "Hello Taylor,")]
    [InlineData("next-semester-availability", "--request-link", "https://example.invalid/form", "https://example.invalid/form")]
    [InlineData("lets-glow-schedule", "--image-source", "https://example.invalid/glow.png", "https://example.invalid/glow.png")]
    [InlineData("lets-glow-announcements", "--announcement", "Glow climbing starts at 6.", "Glow climbing starts at 6.")]
    [InlineData("lets-glow-requests", "--request-title", "Bring a friend", "Bring a friend")]
    [InlineData("tower-of-power-schedule", "--image-source", "https://example.invalid/tower.png", "https://example.invalid/tower.png")]
    [InlineData("tower-of-power-announcements", "--announcement", "Scores are posted.", "Scores are posted.")]
    [InlineData("tower-of-power-requests", "--request-body", "Sign up at the front desk.", "Sign up at the front desk.")]
    public void AdditionalPresetsAcceptEditorExportAndSendOptions(string alias, string option, string value, string expectedHtml)
    {
        string template = Assert.IsType<string>(CustomEmailDraftService.GetTemplateName(alias));
        var (editor, _) = CustomEmailCommand.Parse(template, [option, value], allowGuiRecipients: true);
        var (draft, output) = CustomEmailCommand.Parse(template,
            ["--to-id", "12", option, value, "--out", "preset.eml"], export: true);
        var (send, _) = CustomEmailCommand.Parse(template,
            ["--to-email", "staff@example.invalid", option, value], launch: "send");
        Assert.Equal(template, editor.Template);
        Assert.Equal(template, send.Template);
        Assert.Equal("preset.eml", output);

        var email = EmailTypeService.CreateEmailTypes().Single(type => type.displayName == template);
        CustomEmailDraftService.Apply(email, draft);
        Assert.Contains(expectedHtml, EmailContentService.BuildHtmlBody(email));
    }

    [Fact]
    public void DirectSendAcceptsAnExplicitAddressAndBuildsSendableMime()
    {
        var (draft, _) = CustomEmailCommand.Parse("Custom",
            ["--to-email", "alex@example.invalid", "--subject", "Test", "--body", "Sample"],
            launch: "send");
        var (to, cc) = CustomEmailDraftService.ResolveRecipients(draft, []);

        string mime = EmlEmailService.BuildMessageContent(to, cc, "Test", "<p>Sample</p>", unsent: false);

        Assert.StartsWith("To: alex@example.invalid\r\n", mime);
        Assert.DoesNotContain("X-Unsent:", mime);
    }

    [Fact]
    public void DirectSendRequiresAToRecipient()
    {
        var error = Assert.Throws<ArgumentException>(() => CustomEmailCommand.Parse("Custom",
            ["--subject", "Test", "--body", "Sample", "--cc-email", "alex@example.invalid"], launch: "send"));
        Assert.Contains("To recipient", error.Message);
    }

    [Fact]
    public void DirectSendRejectsAnInvalidAddress()
    {
        var error = Assert.Throws<ArgumentException>(() => CustomEmailCommand.Parse("Custom",
            ["--subject", "Test", "--body", "Sample", "--to-email", "invalid-address"], launch: "send"));
        Assert.Contains("valid email address", error.Message);
    }

    [Theory]
    [InlineData("custom", "Custom")]
    [InlineData("interview-offer", "Interview Offer")]
    [InlineData("position-offer", "Position Offer")]
    [InlineData("position-rejection", "Position Rejection")]
    [InlineData("announcements", "Announcements")]
    public void GuiPrefillPreservesTemplateContentAndRecipientPairs(string preset, string template)
    {
        Assert.Equal(template, CustomEmailDraftService.GetTemplateName(preset));
        var (draft, output) = CustomEmailCommand.Parse(template,
            ["--recipient", "alex@example.invalid", "Alex", "--subject", "Test subject",
             "--recipient", "sam@example.invalid", "Sam", "--body", "Sample body",
             "--recipient", "jordan@example.invalid", "Jordan"], allowGuiRecipients: true);

        var payload = Assert.IsType<CustomEmailDraft>(
            JsonSerializer.Deserialize<CustomEmailDraft>(JsonSerializer.Serialize(draft)));
        Assert.Equal(template, payload.Template);
        Assert.Equal("Test subject", payload.Subject);
        Assert.Equal("Sample body", payload.Body);
        Assert.False(payload.OpenPreview);
        Assert.Null(output);
        Assert.Empty(payload.To);
        Assert.Empty(payload.Cc);
        Assert.Collection(Assert.IsType<MassEmailRecipientPrefill[]>(payload.MassRecipients),
            row => Assert.Equal(new MassEmailRecipientPrefill("alex@example.invalid", "Alex"), row),
            row => Assert.Equal(new MassEmailRecipientPrefill("sam@example.invalid", "Sam"), row),
            row => Assert.Equal(new MassEmailRecipientPrefill("jordan@example.invalid", "Jordan"), row));
    }

    [Fact]
    public void GuiPrefillWithoutMassRecipientsKeepsStaffSelection()
    {
        var (draft, _) = CustomEmailCommand.Parse("Custom",
            ["--to", "Alex Tester", "--subject", "Test"], allowGuiRecipients: true);

        Assert.Null(draft.MassRecipients);
        Assert.Equal("Alex Tester", Assert.Single(draft.To).Name);
    }

    [Theory]
    [InlineData("--expand-all", true)]
    [InlineData("--collapse-all", false)]
    public void GuiPrefillCarriesComposerSettings(string sectionOption, bool expanded)
    {
        var (draft, _) = CustomEmailCommand.Parse("Custom",
            [sectionOption, "--recipient-mode", "mass", "--day", "thursday"], allowGuiRecipients: true);

        var payload = JsonSerializer.Deserialize<CustomEmailDraft>(JsonSerializer.Serialize(draft))!;
        Assert.Equal(expanded, payload.ExpandSections);
        Assert.True(payload.OpenInMassMode);
        Assert.Equal("Thursday", payload.AvailabilityFilter);
        Assert.Null(payload.MassRecipients);
    }

    [Theory]
    [InlineData("Custom", "--recipient", "alex@example.invalid")]
    [InlineData("Custom", "--recipient", "invalid", "Alex")]
    [InlineData("Custom", "--recipient", "alex@example.invalid", " ")]
    [InlineData("Custom", "--recipient", "alex@example.invalid", "Alex", "--recipient", "ALEX@example.invalid", "Sam")]
    [InlineData("Custom", "--recipient", "alex@example.invalid", "Alex", "--to", "Alex Tester")]
    [InlineData("Custom", "--recipient", "alex@example.invalid", "Alex", "--greeting", "Hello all")]
    [InlineData("Custom", "--recipient-mode", "staff", "--recipient", "alex@example.invalid", "Alex")]
    [InlineData("Custom", "--recipient-mode", "mass", "--to", "Alex Tester")]
    [InlineData("Custom", "--recipient-mode", "invalid")]
    [InlineData("Custom", "--expand-all", "--collapse-all")]
    [InlineData("Custom", "--day", "Thursday", "--no-availability")]
    public void GuiPrefillRejectsInvalidOrConflictingRecipients(string template, params string[] options)
    {
        Assert.Throws<ArgumentException>(() => CustomEmailCommand.Parse(template, options, allowGuiRecipients: true));
    }

    [Fact]
    public void CustomThemeSurvivesComposerPayloadRoundTrip()
    {
        var (draft, _) = CustomEmailCommand.Parse("Custom", ["--theme", "lets-glow", "--collapse-all"],
            allowGuiRecipients: true);

        var payload = JsonSerializer.Deserialize<CustomEmailDraft>(JsonSerializer.Serialize(draft))!;
        Assert.Equal("lets-glow", payload.Theme);
        Assert.False(payload.ExpandSections);
    }

    [Theory]
    [InlineData("Custom", "unknown")]
    [InlineData("Announcements", "christmas")]
    public void InvalidThemeOrPresetIsRejected(string template, string theme)
    {
        Assert.Throws<ArgumentException>(() => CustomEmailCommand.Parse(template, ["--theme", theme],
            allowGuiRecipients: true));
    }

    [Fact]
    public void NonGuiEmailParsingRejectsPrefillRecipients()
    {
        Assert.Throws<ArgumentException>(() => CustomEmailCommand.Parse("Custom",
            ["--recipient", "alex@example.invalid", "Alex"], launch: "--outlook"));
    }

    [Theory]
    [InlineData("custom")]
    [InlineData("interview-offer")]
    [InlineData("position-offer")]
    [InlineData("position-rejection")]
    [InlineData("welcome-to-the-climbing-tower-team")]
    public async Task MassDraftCommandWritesSeparatePersonalizedUnsentMessages(string preset)
    {
        using var output = new DraftOutput();
        string[] options = [preset, "--out-dir", output.Path,
            "--recipient", "alex@example.invalid", "Alex",
            "--recipient", "sam@example.invalid", "Sam",
            "--recipient", "jordan@example.invalid", "Jordan"];
        if (preset == "custom")
        {
            options = [..options, "--subject", "Custom batch test", "--body", "Sample body", "--theme", "christmas"];
        }

        Assert.Equal(0, await CustomEmailCommand.OpenMassDraftsAsync(options));

        var messages = Directory.GetFiles(output.Path, "*.eml").Select(File.ReadAllText).ToArray();
        Assert.Equal(3, messages.Length);
        AssertDraft(messages, "alex@example.invalid", "Alex", preset == "custom" ? "#9d263c" : null);
        AssertDraft(messages, "sam@example.invalid", "Sam");
        AssertDraft(messages, "jordan@example.invalid", "Jordan");
    }

    [Theory]
    [InlineData("position-offer")]
    [InlineData("position-offer", "--recipient", "alex@example.invalid")]
    [InlineData("position-offer", "--recipient", "alex@example.invalid", "Alex", "--recipient", "invalid", "Sam")]
    [InlineData("position-offer", "--recipient", "alex@example.invalid", "Alex", "--recipient", "ALEX@example.invalid", "Sam")]
    [InlineData("custom", "--recipient", "alex@example.invalid", "Alex")]
    [InlineData("announcements", "--recipient", "alex@example.invalid", "Alex")]
    [InlineData("welcome", "--recipient", "alex@example.invalid", "Alex")]
    public async Task InvalidMassDraftBatchWritesNothing(string preset, params string[] options)
    {
        using var output = new DraftOutput();

        Assert.Equal(2, await CustomEmailCommand.OpenMassDraftsAsync([preset, "--out-dir", output.Path, ..options]));

        Assert.Empty(Directory.EnumerateFileSystemEntries(output.Path));
    }

    private static void AssertDraft(string[] messages, string address, string firstName, string? themeColor = null)
    {
        string message = Assert.Single(messages.Where(item => item.Contains($"To: {address}\r\n", StringComparison.Ordinal)));
        Assert.StartsWith("X-Unsent: 1\r\n", message);
        Assert.DoesNotContain("\r\nCc:", message);
        var htmlPart = Regex.Match(message,
            "Content-Type: text/html;[^\r\n]*\r\nContent-Transfer-Encoding: base64\r\n\r\n(?<body>.+?)\r\n--",
            RegexOptions.Singleline);
        Assert.True(htmlPart.Success, "Expected a base64 HTML MIME part.");
        string html = Encoding.UTF8.GetString(Convert.FromBase64String(htmlPart.Groups["body"].Value));
        Assert.Contains($"Hello {firstName},", html);
        if (themeColor is not null)
        {
            Assert.Contains(themeColor, html);
        }
    }

    private sealed class DraftOutput : IDisposable
    {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("scv2-cli-tests-");

        public string Path => directory.FullName;

        public void Dispose()
        {
            foreach (var file in directory.EnumerateFiles("MassEmail_*.eml"))
            {
                file.Delete();
            }

            directory.Delete();
        }
    }
}
