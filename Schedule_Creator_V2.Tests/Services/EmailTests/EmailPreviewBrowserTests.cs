using System.Net;
using System.Net.Sockets;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Schedule_Creator_V2.Tests.Services.Email;

public sealed class EmailPreviewBrowserTests
{
    [WebView2SmokeFact]
    public async Task PreviewDisplaysEmbeddedContentAndBlocksActivity()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        string externalAddress = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
        string pixel = Convert.ToBase64String(EmailImageTestData.Create(".png"));
        string html = $$"""
            <!doctype html><html><head>
            <link rel="stylesheet" href="{{externalAddress}}style.css">
            </head><body>
            <table><tr><td style="background-image:url('{{externalAddress}}background.png')">
            <strong id="body">Preview check</strong></td></tr></table>
            <img id="embedded" src="data:image/png;base64,{{pixel}}">
            <img src="{{externalAddress}}image.png">
            <a id="link" href="{{externalAddress}}link">Example link</a>
            <script>document.title = 'Page script ran';</script>
            <!--{{new string(' ', 2_200_000)}}-->
            </body></html>
            """;

        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            _ = dispatcher.InvokeAsync(async () =>
            {
                EmailPreviewWindow? window = null;
                try
                {
                    window = new EmailPreviewWindow("Security preview test", html)
                    {
                        Left = -10000,
                        ShowActivated = false,
                        ShowInTaskbar = false
                    };
                    var view = (WebView2)window.FindName("EmailPreviewBrowser");
                    var loaded = new TaskCompletionSource<CoreWebView2NavigationCompletedEventArgs>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    view.CoreWebView2InitializationCompleted += (_, initialization) =>
                    {
                        if (initialization.IsSuccess)
                        {
                            view.CoreWebView2.NavigationCompleted += (_, navigation) => loaded.TrySetResult(navigation);
                        }
                        else
                        {
                            loaded.TrySetException(initialization.InitializationException);
                        }
                    };
                    window.Show();
                    Assert.True((await loaded.Task.WaitAsync(TimeSpan.FromSeconds(15))).IsSuccess);
                    var browser = view.CoreWebView2;
                    string source = browser.Source;
                    Assert.False(browser.Settings.IsScriptEnabled);
                    Assert.Equal("\"Preview check\"", await browser.ExecuteScriptAsync(
                        "document.querySelector('table strong').textContent"));
                    Assert.Equal("1", await browser.ExecuteScriptAsync("document.querySelector('#embedded').naturalWidth"));
                    Assert.Equal("true", await browser.ExecuteScriptAsync(
                        "document.body.textContent.includes('Linked image hidden in preview')"));
                    Assert.Equal("\"\"", await browser.ExecuteScriptAsync("document.title"));
                    Assert.False(listener.Pending(), "Opening the preview contacted the loopback listener.");

                    Assert.Equal("false", await browser.ExecuteScriptAsync("document.querySelector('#link').hasAttribute('href')"));
                    await browser.ExecuteScriptAsync("document.querySelector('#link').click()");
                    Assert.Equal(source, browser.Source);
                    Assert.False(listener.Pending(), "Clicking the preview link contacted the loopback listener.");

                    var blocked = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    browser.NavigationStarting += (_, request) => blocked.TrySetResult(request.Cancel);
                    browser.Navigate("about:blank");
                    Assert.True(await blocked.Task.WaitAsync(TimeSpan.FromSeconds(5)));
                    Assert.Equal(source, browser.Source);
                    finished.SetResult();
                }
                catch (Exception exception)
                {
                    finished.SetException(exception);
                }
                finally
                {
                    window?.Close();
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
                }
            });
            Dispatcher.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(25));
    }

    private sealed class WebView2SmokeFactAttribute : FactAttribute
    {
        public WebView2SmokeFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SCV2_RUN_WEBVIEW2_TESTS") != "1")
            {
                Skip = "Requires the WebView2 Runtime and an interactive Windows desktop.";
            }
        }
    }
}
