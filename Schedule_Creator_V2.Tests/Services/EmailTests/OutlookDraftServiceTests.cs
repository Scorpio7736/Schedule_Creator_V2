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
        using var client = new HttpClient(new DraftHandler(mime));
        await OutlookDraftService.PostDraftAsync(client, "test-token", mime, CancellationToken.None);
    }

    private sealed class DraftHandler(string mime) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://graph.microsoft.com/v1.0/me/messages", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            Assert.NotNull(request.Content);
            Assert.Equal("text/plain", request.Content.Headers.ContentType?.MediaType);
            string body = await request.Content.ReadAsStringAsync(cancellationToken);
            Assert.Equal(mime, Encoding.UTF8.GetString(System.Convert.FromBase64String(body)));
            return new HttpResponseMessage(HttpStatusCode.Created);
        }
    }
}
