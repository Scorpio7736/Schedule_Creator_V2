using Schedule_Creator_V2.ExtensionMethods;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.Services.Database;
using Schedule_Creator_V2.Navigation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Schedule_Creator_V2
{
    /// <summary>
    /// Interaction logic for Remove_Days_Off.xaml
    /// </summary>
    public partial class Remove_Days_Off : Page
    {
        public Remove_Days_Off() : this(null)
        {
        }

        internal Remove_Days_Off(DaysOffDraft? draft)
        {
            InitializeComponent();
            var staff = DatabaseRead.ReadStaff();
            StaffComboBox.ItemsSource = staff;
            if (draft is not null)
            {
                StaffComboBox.SelectedItem = draft.Staff.Resolve(staff);
                StartDatePicker.SelectedDate = draft.Start.ToDateTime(TimeOnly.MinValue);
                EndDatePicker.SelectedDate = draft.End.ToDateTime(TimeOnly.MinValue);
            }
        }

        private void ErrorLabel(Label label)
        {
            label.Foreground = new SolidColorBrush(Colors.Red);
            label.FontWeight = FontWeights.Bold;
        }

        private void ResetLabel(Label label)
        {
            label.Foreground = new SolidColorBrush(Colors.Black);
            label.FontWeight = FontWeights.Normal;
        }

        private void SaveBtnClick(object sender, RoutedEventArgs e)
        {
            ResetLabel(StaffMemberLabel);
            ResetLabel(StartDateLabel);
            ResetLabel(EndDateLabel);

            bool hasStaff = StaffComboBox.HasValue();
            bool hasStartDate = StartDatePicker.HasValue();
            bool hasEndDate = EndDatePicker.HasValue();

            DateOnly? startDate = hasStartDate
                ? DateOnly.FromDateTime(StartDatePicker.SelectedDate.Value)
                : null;

            DateOnly? endDate = hasEndDate
                ? DateOnly.FromDateTime(EndDatePicker.SelectedDate.Value)
                : null;

            bool validDateRange =
                startDate.HasValue
                &&
                endDate.HasValue
                &&
                startDate.Value.StartIsBeforeEnd(endDate.Value);

            if (
                hasStaff
                &&
                hasStartDate
                &&
                hasEndDate
                &&
                validDateRange
               )
            {
                int id = ((Staff)StaffComboBox.SelectedItem).id;

                int removed = DatabaseDaysOff.Remove(id, startDate!.Value, endDate!.Value);
                Messages.Display(removed switch
                {
                    < 0 => new Message("That staff member is no longer in the database.", "Staff Not Found"),
                    0 => new Message("No saved days off match those dates.", "Days Off"),
                    _ => new Message($"Removed {removed} day-off entries.", "Days Off Removed")
                });
            }
            else
            {
                List<string> errors = new List<string>();

                if (!hasStaff)
                {
                    ErrorLabel(StaffMemberLabel);
                    errors.Add("Staff member");
                }

                if (!hasStartDate)
                {
                    ErrorLabel(StartDateLabel);
                    errors.Add("Start date");
                }

                if (!hasEndDate)
                {
                    ErrorLabel(EndDateLabel);
                    errors.Add("End date");
                }

                if (
                    hasStartDate
                    &&
                    hasEndDate
                    &&
                    !validDateRange
                   )
                {
                    ErrorLabel(StartDateLabel);
                    ErrorLabel(EndDateLabel);
                    errors.Add("Start date is after end date");
                }

                string errorString =
                    $"Invalid inputs: {string.Join(", ", errors)}";

                Messages.Display(
                    new Error(1000, errorString)
                );
            }
        }

        private void CancelBtnClick(object sender, RoutedEventArgs e)
        {
            StaffComboBox.SelectedItem = null;
            StartDatePicker.SelectedDate = null;
            EndDatePicker.SelectedDate = null;
        }
    }
}
