using System;
using System.Windows;
using System.Threading;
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

        public EmailPreviewWindow(
            string subject,
            string htmlContent)
        {
            InitializeComponent();

            ArgumentNullException.ThrowIfNull(htmlContent);

            this.htmlContent = htmlContent;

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

        private void EmailPreviewWindow_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            EmailPreviewBrowser.NavigateToString(
                EmailPreviewImages.HideLinkedImages(htmlContent));
        }

        private void CloseButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            Close();
        }
    }
}
