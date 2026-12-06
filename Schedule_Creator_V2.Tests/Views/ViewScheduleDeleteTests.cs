using System.Windows;

namespace Schedule_Creator_V2.Tests.Views;

public class ViewScheduleDeleteTests
{
    private const string SelectedName = "Director's Schedule";
    private const string OtherName = "Other Schedule";

    [Fact]
    public Task NoSelection_ShowsInformationWithoutDeleting() => RunOnStaThread(() =>
    {
        var page = CreatePage();
        var messages = new List<(MessageBoxButton Buttons, MessageBoxImage Icon)>();

        page.DeleteSelectedSchedule(_ => Assert.Fail("Deletion requires a selection."),
            _ => throw new InvalidOperationException("Confirmation requires a selection."),
            (_, _, buttons, icon) =>
            {
                messages.Add((buttons, icon));
                return MessageBoxResult.OK;
            });

        Assert.Equal((MessageBoxButton.OK, MessageBoxImage.Information), Assert.Single(messages));
        Assert.Equal(new[] { SelectedName, OtherName }, page.ScheduleComboBox.Items.Cast<string>());
    });

    [Fact]
    public Task DeclinedConfirmation_PreservesSelectionAndGrid() => RunOnStaThread(() =>
    {
        var page = CreatePage(SelectedName);
        var rows = page.ScheduleGrid.ItemsSource;
        var prompts = new List<string>();

        page.DeleteSelectedSchedule(_ => Assert.Fail("Deletion requires confirmation."),
            name =>
            {
                prompts.Add(name);
                return false;
            }, (_, _, _, _) => throw new InvalidOperationException("Cancellation should not show a message."));

        Assert.Equal(SelectedName, Assert.Single(prompts));
        Assert.Equal(SelectedName, page.ScheduleComboBox.SelectedItem);
        Assert.Equal(new[] { SelectedName, OtherName }, page.ScheduleComboBox.Items.Cast<string>());
        Assert.Same(rows, page.ScheduleGrid.ItemsSource);
    });

    [Fact]
    public Task ConfirmedDeletion_DeletesSelectedNameAndClearsGrid() => RunOnStaThread(() =>
    {
        var page = CreatePage(SelectedName);
        var actions = new List<string>();

        page.DeleteSelectedSchedule(actions.Add, name =>
        {
            actions.Add($"Confirm {name}");
            return true;
        }, (_, _, _, _) => throw new InvalidOperationException("Successful deletion should not show a message."));

        Assert.Equal(new[] { $"Confirm {SelectedName}", SelectedName }, actions);
        Assert.Equal(OtherName, Assert.Single(page.ScheduleComboBox.Items.Cast<string>()));
        Assert.Null(page.ScheduleComboBox.SelectedItem);
        Assert.Null(page.ScheduleGrid.SelectedItem);
        Assert.Null(page.ScheduleGrid.ItemsSource);
    });

    [Fact]
    public Task SessionOptOut_DeletesNextScheduleWithoutPromptingAgain() => RunOnStaThread(() =>
    {
        var page = CreatePage(SelectedName);
        var session = new DeletionConfirmation();
        var prompted = new List<string>();
        var deleted = new List<string>();

        bool ConfirmDelete(string name) => session.ConfirmSchedule(() =>
        {
            prompted.Add(name);
            return (true, true);
        });

        page.DeleteSelectedSchedule(deleted.Add, ConfirmDelete,
            (_, _, _, _) => throw new InvalidOperationException("Unexpected message during the first deletion."));
        Assert.Equal(SelectedName, Assert.Single(deleted));

        page.ScheduleComboBox.SelectedItem = OtherName;
        page.DeleteSelectedSchedule(deleted.Add, ConfirmDelete,
            (_, _, _, _) => throw new InvalidOperationException("Unexpected message during the second deletion."));

        Assert.Equal(SelectedName, Assert.Single(prompted));
        Assert.Equal(new[] { SelectedName, OtherName }, deleted);
        Assert.Empty(page.ScheduleComboBox.Items.Cast<string>());
        Assert.Null(page.ScheduleGrid.ItemsSource);
    });

    [Fact]
    public Task FailedDeletion_ShowsErrorAndPreservesSelectionAndGrid() => RunOnStaThread(() =>
    {
        var page = CreatePage(SelectedName);
        var rows = page.ScheduleGrid.ItemsSource;
        var messages = new List<(string Text, MessageBoxImage Icon)>();
        const string failureMessage = "Database unavailable";

        page.DeleteSelectedSchedule(_ => throw new InvalidOperationException(failureMessage), _ => true,
            (text, _, _, icon) =>
            {
                messages.Add((text, icon));
                return MessageBoxResult.OK;
            });

        var error = Assert.Single(messages);
        Assert.Equal(MessageBoxImage.Error, error.Icon);
        Assert.Contains(failureMessage, error.Text);
        Assert.Equal(SelectedName, page.ScheduleComboBox.SelectedItem);
        Assert.Equal(new[] { SelectedName, OtherName }, page.ScheduleComboBox.Items.Cast<string>());
        Assert.Same(rows, page.ScheduleGrid.ItemsSource);
    });

    private static View_Schedule CreatePage(string? name = null)
    {
        var page = new View_Schedule(name, () => [SelectedName, OtherName], _ => []);
        if (name is not null)
        {
            var row = new object();
            page.ScheduleGrid.ItemsSource = new[] { row };
            page.ScheduleGrid.SelectedItem = row;
        }

        return page;
    }

    private static Task RunOnStaThread(Action test)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                test();
                completion.SetResult();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
}
