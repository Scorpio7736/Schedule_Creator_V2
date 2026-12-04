using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using Azure.Core;
using Azure.Identity;

namespace Schedule_Creator_V2.Services.Email;

internal static class OutlookDraftService
{
    internal static Task SaveAsync(string mimeContent) =>
        SubmitAsync(mimeContent, "Mail.ReadWrite", "--outlook-draft", PostDraftAsync);

    internal static Task SendAsync(string mimeContent) =>
        SubmitAsync(mimeContent, "Mail.Send", "email send", PostSendAsync);

    private static async Task SubmitAsync(string mimeContent, string permission, string command,
        Func<HttpClient, string, string, CancellationToken, Task> post)
    {
        string? clientId = Environment.GetEnvironmentVariable("SCV2_OUTLOOK_CLIENT_ID");
        if (!Guid.TryParse(clientId, out var applicationId) || applicationId == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"Set SCV2_OUTLOOK_CLIENT_ID to your Microsoft Entra app registration's application ID before using {command}.");
        }

        string? tenant = Environment.GetEnvironmentVariable("SCV2_OUTLOOK_TENANT_ID");
        var credential = new InteractiveBrowserCredential(new InteractiveBrowserCredentialOptions
        {
            ClientId = applicationId.ToString(),
            TenantId = string.IsNullOrWhiteSpace(tenant) ? "common" : tenant.Trim(),
            RedirectUri = new Uri("http://localhost")
        });

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        AccessToken token = await credential.GetTokenAsync(
            new TokenRequestContext([$"https://graph.microsoft.com/{permission}"]), timeout.Token);
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        await post(client, token.Token, mimeContent, timeout.Token);
    }

    internal static Task PostDraftAsync(HttpClient client, string accessToken, string mimeContent,
        CancellationToken cancellationToken) =>
        PostMimeAsync(client, accessToken, mimeContent, "messages", HttpStatusCode.Created, "create the draft", cancellationToken);

    internal static Task PostSendAsync(HttpClient client, string accessToken, string mimeContent,
        CancellationToken cancellationToken) =>
        PostMimeAsync(client, accessToken, mimeContent, "sendMail", HttpStatusCode.Accepted, "accept the send request", cancellationToken);

    private static async Task PostMimeAsync(HttpClient client, string accessToken, string mimeContent,
        string endpoint, HttpStatusCode expectedStatus, string action, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://graph.microsoft.com/v1.0/me/{endpoint}")
        {
            Content = new StringContent(Convert.ToBase64String(Encoding.UTF8.GetBytes(mimeContent)),
                Encoding.ASCII, "text/plain")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await client.SendAsync(request, cancellationToken);
        if (response.StatusCode != expectedStatus)
        {
            throw new InvalidOperationException($"Microsoft Graph did not {action} (HTTP {(int)response.StatusCode}).");
        }
    }
}
