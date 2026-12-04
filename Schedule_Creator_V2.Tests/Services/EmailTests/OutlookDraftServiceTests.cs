using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Schedule_Creator_V2.Services.Email;

namespace Schedule_Creator_V2.Tests.Services.Email;

public sealed class OutlookDraftServiceTests
{
    [Fact]
    public async Task PostDraftUsesTheDraftsEndpointAndPreservesMime()
    {
        const string mime = "To: applicant@example.com\r\nSubject: Test\r\n\r\nSample draft";
        using var client = new HttpClient(new GraphHandler(mime, "messages", HttpStatusCode.Created));
        await OutlookDraftService.PostDraftAsync(client, "test-token", mime, CancellationToken.None);
    }

    [Theory]
    [InlineData(HttpStatusCode.Accepted)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task PostSendUsesSendMailAndRequiresAcceptance(HttpStatusCode status)
    {
        const string mime = "To: applicant@example.com\r\nSubject: Test\r\n\r\nSample message";
        using var client = new HttpClient(new GraphHandler(mime, "sendMail", status));
        Task send = OutlookDraftService.PostSendAsync(client, "test-token", mime, CancellationToken.None);
        if (status == HttpStatusCode.Accepted)
        {
            await send;
        }
        else
        {
            var error = await Assert.ThrowsAsync<System.InvalidOperationException>(() => send);
            Assert.Contains("HTTP 403", error.Message);
        }
    }

    private sealed class GraphHandler(string mime, string endpoint, HttpStatusCode status) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal($"https://graph.microsoft.com/v1.0/me/{endpoint}", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            Assert.NotNull(request.Content);
            Assert.Equal("text/plain", request.Content.Headers.ContentType?.MediaType);
            string body = await request.Content.ReadAsStringAsync(cancellationToken);
            Assert.Equal(mime, Encoding.UTF8.GetString(System.Convert.FromBase64String(body)));
            return new HttpResponseMessage(status);
        }
    }
}
