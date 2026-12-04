using System;
using System.Windows;
using System.Threading;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Schedule_Creator_V2.Services.Email;

namespace Schedule_Creator_V2
{
    public partial class EmailPreviewWindow : Window
    {
        internal static void ShowStandalone(string subject, string html)
        {
            var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try
                {
                    var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                    application.Run(new EmailPreviewWindow(subject, html) { WindowStartupLocation = WindowStartupLocation.CenterScreen });
                    result.SetResult();
                }
                catch (Exception ex)
                {
                    result.SetException(ex);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            result.Task.GetAwaiter().GetResult();
        }

        private readonly string htmlContent;
        private bool closed;

        public EmailPreviewWindow(
            string subject,
            string htmlContent)
        {
            InitializeComponent();

            ArgumentNullException.ThrowIfNull(htmlContent);

            this.htmlContent = htmlContent;
            EmailPreviewBrowser.CreationProperties = new CoreWebView2CreationProperties
            {
                UserDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Schedule_Creator_V2", "EmailPreview"),
                IsInPrivateModeEnabled = true
            };

            SubjectTextBlock.Text =
                string.IsNullOrWhiteSpace(subject)
                    ? "No subject"
                    : subject;

            Title =
                string.IsNullOrWhiteSpace(subject)
                    ? "Email Preview"
                    : $"Email Preview - {subject}";

            Loaded += EmailPreviewWindow_Loaded;
        }

        private async void EmailPreviewWindow_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            Loaded -= EmailPreviewWindow_Loaded;
            try
            {
                await EmailPreviewBrowser.EnsureCoreWebView2Async();
                if (!closed)
                {
                    var browser = EmailPreviewBrowser.CoreWebView2;
                    browser.NavigationCompleted += (_, navigation) =>
                    {
                        if (!navigation.IsSuccess &&
                            navigation.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                        {
                            ShowPreviewError("SCV2 could not display the email preview.");
                        }
                    };
                    EmailPreviewDocument.Open(browser, htmlContent);
                }
            }
            catch (WebView2RuntimeNotFoundException)
            {
                ShowPreviewError("Email preview requires the Microsoft Edge WebView2 Runtime.");
            }
            catch (Exception exception) when (exception is InvalidOperationException or COMException or IOException or UnauthorizedAccessException)
            {
                ShowPreviewError("SCV2 could not start the email preview.");
            }
        }

        private void ShowPreviewError(string message)
        {
            if (!closed)
            {
                EmailPreviewBrowser.Visibility = Visibility.Collapsed;
                PreviewErrorText.Text = message;
                PreviewErrorText.Visibility = Visibility.Visible;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            closed = true;
            EmailPreviewBrowser.Dispose();
            base.OnClosed(e);
        }

        private void CloseButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            Close();
        }
    }
}
