using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;

namespace Schedule_Creator_V2.Tests.Views;

public sealed class EmailRecipientSelectionTests
{
    [Fact]
    public async Task AvailabilityTimesBindingRefreshesForTheSameRecipient()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var staff = new Staff(1, "Test", "", "Staff", Positions.Attendant,
                    "test@example.com", false, null, null);
                var recipient = new EmailRecipientSelection(staff)
                {
                    AvailableTimes = "9:00 AM–12:00 PM",
                    IsTo = true
                };
                var times = new TextBlock { DataContext = recipient };
                times.SetBinding(TextBlock.TextProperty, new Binding(nameof(EmailRecipientSelection.AvailableTimes)));
                Assert.Equal("9:00 AM–12:00 PM", times.Text);

                // A day filter can keep the same recipients while changing their times.
                recipient.AvailableTimes = "1:00 PM–4:00 PM";
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                Assert.Equal("1:00 PM–4:00 PM", times.Text);
                Assert.Same(recipient, times.DataContext);
                Assert.True(recipient.IsTo);
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completion.Task;
    }
}
