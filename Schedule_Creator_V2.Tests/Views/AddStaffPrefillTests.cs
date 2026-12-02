using System.Threading;
using System.Threading.Tasks;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Navigation;
using Xunit;

namespace Schedule_Creator_V2.Tests.Views;

public class AddStaffPrefillTests
{
    [Theory]
    [InlineData(null, null, null)]
    [InlineData("Middle", Positions.Attendant, "test.testing@example.com")]
    public async Task PopulatesSuppliedFields(string? middleName, Positions? position, string? email)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var page = new Add_Staff(new AddStaffPrefill("Test", middleName, "Testing", position, email));
                Assert.Equal("Test", page.FirstNameBox.Text);
                Assert.Equal(middleName ?? string.Empty, page.MiddleNameBox.Text);
                Assert.Equal("Testing", page.LastNameBox.Text);
                Assert.Equal(email ?? string.Empty, page.StudentEmailBox.Text);
                Assert.Equal(position, page.JobPositionComboBox.SelectedItem);
                completion.SetResult();
            }
            catch (System.Exception exception)
            {
                completion.SetException(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completion.Task;
    }
}
