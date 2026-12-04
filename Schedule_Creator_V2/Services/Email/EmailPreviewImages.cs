using System.Net;
using System.Text.RegularExpressions;

namespace Schedule_Creator_V2.Services.Email;

internal static class EmailPreviewImages
{
    // Process the img tags emitted by the email renderers, including quoted attribute values.
    private static readonly Regex ImageTag = new(
        """<img(?:>|[\s/](?:[^"'<>]+|"[^"]*"|'[^']*')*>)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private static readonly Regex Attribute = new(
        """\s+(?<name>[^\s="'<>/`]+)(?:\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)'|(?<value>[^\s"'=<>`]+)))?""",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal static string HideLinkedImages(string html) =>
        ImageTag.Replace(html, image =>
        {
            bool hasLinkedSource = false;
            string safeImage = Attribute.Replace(image.Value, attribute =>
            {
                string name = attribute.Groups["name"].Value.ToLowerInvariant();
                if (name is "srcset" or "lowsrc" or "dynsrc")
                {
                    return string.Empty;
                }

                if (name == "src")
                {
                    string source = WebUtility.HtmlDecode(attribute.Groups["value"].Value).Trim();
                    hasLinkedSource |= !source.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase);
                }

                return attribute.Value;
            });

            return hasLinkedSource
                ? """<span style="display:inline-block;padding:8px;background-color:#eef3f1;color:#334155;">Linked image hidden in preview</span>"""
                : safeImage;
        });
}
