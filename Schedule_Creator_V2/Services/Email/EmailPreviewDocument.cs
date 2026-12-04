using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;

namespace Schedule_Creator_V2.Services.Email;

internal static class EmailPreviewDocument
{
    private const string TagBody = """(?:[^"'<>]+|"[^"]*"|'[^']*')*""";
    private static readonly Regex PreviewTags = new(
        """<(?<name>a|area|link|meta)(?:>|[\s/]""" + TagBody + ">)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex TagAttributes = new(
        """\s+(?<name>[^\s="'<>/`]+)(?:\s*=\s*(?:"[^"]*"|'[^']*'|[^\s"'=<>`]+))?""",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private const string ResponseHeaders =
        "Content-Type: text/html; charset=utf-8\r\n" +
        "Cache-Control: no-store\r\n" +
        "X-Content-Type-Options: nosniff\r\n" +
        "X-DNS-Prefetch-Control: off\r\n" +
        "Content-Security-Policy: sandbox; default-src 'none'; img-src data:; style-src 'unsafe-inline'; " +
        "base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\n";

    internal static void Open(CoreWebView2 browser, string html)
    {
        string address = $"https://scv2-preview.invalid/{Guid.NewGuid():N}";
        byte[] document = Encoding.UTF8.GetBytes(PrepareMarkup(html));

        browser.Settings.IsScriptEnabled = false;
        browser.Settings.IsWebMessageEnabled = false;
        browser.Settings.AreHostObjectsAllowed = false;
        browser.Settings.AreDevToolsEnabled = false;
        browser.Settings.AreDefaultContextMenusEnabled = false;
        browser.Settings.AreBrowserAcceleratorKeysEnabled = false;
        browser.Settings.IsStatusBarEnabled = false;

        bool initialNavigationPending = true;
        browser.NavigationStarting += (_, request) =>
        {
            request.Cancel = !initialNavigationPending || request.Uri != address;
            if (!request.Cancel)
            {
                initialNavigationPending = false;
            }
        };
        browser.FrameNavigationStarting += (_, request) => request.Cancel = true;
        browser.NewWindowRequested += (_, request) => request.Handled = true;
        browser.LaunchingExternalUriScheme += (_, request) => request.Cancel = true;
        browser.DownloadStarting += (_, request) =>
        {
            request.Cancel = true;
            request.Handled = true;
        };
        browser.PermissionRequested += (_, request) => request.State = CoreWebView2PermissionState.Deny;

        browser.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All,
            CoreWebView2WebResourceRequestSourceKinds.All);
        browser.WebResourceRequested += (_, request) =>
        {
            if (request.ResourceContext == CoreWebView2WebResourceContext.Document &&
                request.Request.Method == "GET" && request.Request.Uri == address)
            {
                request.Response = browser.Environment.CreateWebResourceResponse(
                    new MemoryStream(document, writable: false), 200, "OK", ResponseHeaders);
            }
            else if (request.ResourceContext != CoreWebView2WebResourceContext.Image ||
                !request.Request.Uri.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
            {
                request.Response = browser.Environment.CreateWebResourceResponse(Stream.Null, 403, "Blocked", "");
            }
        };
        browser.Navigate(address);
    }

    internal static string PrepareMarkup(string html) =>
        PreviewTags.Replace(EmailPreviewImages.HideLinkedImages(html), tag =>
        {
            string name = tag.Groups["name"].Value.ToLowerInvariant();
            // Removing navigation targets also prevents connection warming before navigation is canceled.
            return name switch
            {
                "link" => string.Empty,
                "meta" => TagAttributes.Matches(tag.Value).Any(attribute =>
                    attribute.Groups["name"].Value.Equals("http-equiv", StringComparison.OrdinalIgnoreCase))
                    ? string.Empty : tag.Value,
                _ => TagAttributes.Replace(tag.Value, attribute =>
                    attribute.Groups["name"].Value.ToLowerInvariant() is "href" or "ping" or "target" or "download"
                        ? string.Empty : attribute.Value)
            };
        });
}
