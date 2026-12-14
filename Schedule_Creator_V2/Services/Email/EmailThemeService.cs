
using Schedule_Creator_V2.Models.Records;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Schedule_Creator_V2.Services.Email
{
    public static class EmailThemeService
    {
        internal const string ChristmasTemplateFile = "XMas_Email_Template.html";
        private const string LetsGlowTemplateFile = "Lets_Glow_Email_Template.html";
        private const string TowerOfPowerTemplateFile = "Tower_of_Power_Email_Template.html";

        internal sealed record ThemeOption(string Key, string Name, string TemplateFileName);

        internal static IReadOnlyList<ThemeOption> CustomThemes { get; } =
        [
            new("default", "Default", "Email.html"),
            new("lets-glow", "Let's Glow", LetsGlowTemplateFile),
            new("tower-of-power", "Tower of Power", TowerOfPowerTemplateFile),
            new("christmas", "Christmas", ChristmasTemplateFile)
        ];

        internal static ThemeOption? FindCustomTheme(string? key) =>
            CustomThemes.FirstOrDefault(theme => theme.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

        private const string StyleMarker =
            "{{EMAIL_STYLES}}";

        private const string ColorSchemeMarker =
            "{{COLOR_SCHEME}}";

        private const string StylesDirectory =
            "Styles";

        private static readonly (string Old, string New)[] ChristmasColors =
        [
            ("#eef3f1", "#f7efe5"),
            ("#0f5640", "#174635"),
            ("#bfdbd4", "#f2d39a"),
            ("#f5f7f6", "#fff7ec"),
            ("#54b948", "#9d263c"),
            ("#397665", "#ba8b42"),
            ("#f28c18", "#e8bd72"),
            ("#dbe5df", "#eadcc9"),
            ("#e4efe9", "#f4e6d5"),
            ("#eef7f4", "#fff4df")
        ];

        public static string GetStyleFile(
            EmailType emailType)
        {
            ArgumentNullException.ThrowIfNull(
                emailType);

            string templateName =
                emailType.templateFileName ?? "";

            if (templateName.Equals(
                LetsGlowTemplateFile,
                StringComparison.OrdinalIgnoreCase))
            {
                return "LetsGlowStyles.css";
            }

            if (templateName.Equals(
                TowerOfPowerTemplateFile,
                StringComparison.OrdinalIgnoreCase))
            {
                return "TowerOfPowerStyles.css";
            }

            if (IsChristmasTemplate(emailType))
            {
                return "XMasStyles.css";
            }

            return "DefaultEmailStyles.css";
        }

        internal static bool IsChristmasTemplate(EmailType emailType) =>
            string.Equals(emailType.templateFileName, ChristmasTemplateFile, StringComparison.OrdinalIgnoreCase);

        public static string GetColorScheme(
            EmailType emailType)
        {
            return GetStyleFile(emailType) ==
                "LetsGlowStyles.css"
                    ? "dark"
                    : "light";
        }

        public static string ApplyTheme(
            string html,
            EmailType emailType)
        {
            ArgumentNullException.ThrowIfNull(html);
            ArgumentNullException.ThrowIfNull(emailType);

            string styleFile =
                GetStyleFile(emailType);

            string cssPath = Path.Combine(
                AppContext.BaseDirectory,
                "Models",
                "Objects",
                "Emails",
                StylesDirectory,
                styleFile
            );

            if (!File.Exists(cssPath))
            {
                throw new FileNotFoundException(
                    "Email stylesheet not found.",
                    cssPath);
            }

            string css =
                File.ReadAllText(cssPath);

            if (!html.Contains(StyleMarker))
            {
                throw new InvalidOperationException(
                    "Email.html is missing the " +
                    StyleMarker + " placeholder.");
            }

            // Update the static HTML color values
            // before inserting the selected CSS.
            if (IsChristmasTemplate(emailType))
            {
                // Recolor only style attributes and bgcolor fallbacks so editable text,
                // links and image sources retain their original values.
                html = Regex.Replace(
                    html,
                    """\s(?:style|bgcolor)\s*=\s*(?:"[^"]*"|'[^']*')""",
                    match => ReplaceColors(match.Value, ChristmasColors),
                    RegexOptions.IgnoreCase);
            }
            else
            {
                html = styleFile == "LetsGlowStyles.css"
                    ? LetsGlowThemeService.Apply(html)
                    : ApplyPalette(html, styleFile);
            }

            html = html.Replace(
                StyleMarker,
                css,
                StringComparison.Ordinal);

            html = html.Replace(
                ColorSchemeMarker,
                GetColorScheme(emailType),
                StringComparison.Ordinal);

            return html;
        }

        private static string ApplyPalette(
            string html,
            string styleFile)
        {
            if (styleFile == "DefaultEmailStyles.css")
            {
                return html;
            }

            // These are the existing color tokens in
            // the standard email layout and generated
            // section HTML. Replace only hexadecimal
            // color tokens, not unrelated text.

            (string Old, string New)[] colors;

            colors = new[]
            {
                ("#eef3f1", "#f7cdbd"),
                ("#ffffff", "#fff9f4"),
                ("#0f5640", "#f15a24"),
                ("#bfdbd4", "#f7cdbd"),
                ("#f5f7f6", "#ffffff"),
                ("#54b948", "#f15a24"),
                ("#303936", "#625650"),
                ("#26312d", "#292425"),
                ("#4b5551", "#625650"),
                ("#111111", "#292425"),
                ("#eef7f4", "#fff9f4"),
                ("#397665", "#f15a24")
            };

            return ReplaceColors(html, colors);
        }

        private static string ReplaceColors(string content, (string Old, string New)[] colors)
        {
            return Regex.Replace(
                content,
                @"#[0-9a-fA-F]{6}\b",
                match =>
                {
                    foreach (var color in colors)
                    {
                        if (match.Value.Equals(
                            color.Old,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            return color.New;
                        }
                    }

                    return match.Value;
                });
        }
    }
}
