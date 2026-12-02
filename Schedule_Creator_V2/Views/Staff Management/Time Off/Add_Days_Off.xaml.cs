using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.Services.Database;
using Schedule_Creator_V2.Navigation;
using System.Windows;
using System.Windows.Controls;

namespace Schedule_Creator_V2
{
    /// <summary>
    /// Interaction logic for Add_Days_Off.xaml
    /// </summary>
    public partial class Add_Days_Off : Page
    {
        public Add_Days_Off() : this(null)
        {
        }

        internal Add_Days_Off(DaysOffDraft? draft)
        {
            InitializeComponent();
            var staff = DatabaseRead.ReadStaff();
            StaffComboBox.ItemsSource = staff;
            ReasonBox.MaxLength = DatabaseDaysOff.MaxReasonLength;
            if (draft is not null)
            {
                StaffComboBox.SelectedItem = draft.Staff.Resolve(staff);
                StartDatePicker.SelectedDate = draft.Start.ToDateTime(TimeOnly.MinValue);
                EndDatePicker.SelectedDate = draft.End.ToDateTime(TimeOnly.MinValue);
                ReasonBox.Text = draft.Reason;
            }
        }

        private PageInputsAndLabels GetPageInputsAndLabels()
        {
            return new PageInputsAndLabels(
                new List<PageInput>
                {
                    new PageInput(StaffComboBox, "Staff Selection"),
                    new PageInput(StartDatePicker, "Start Date"),
                    new PageInput(EndDatePicker, "End Date"),
                    new PageInput(ReasonBox, "Reason", true)
                },
                new List<Label>
                {
                    StaffMemberLabel,
                    StartDateLabel,
                    EndDateLabel,
                    ReasonLabel
                }
                );
        }

        private void SaveBtnClick(object sender, RoutedEventArgs e)
        {
            var inputsAndLabels = GetPageInputsAndLabels();
            if (StaffComboBox.SelectedItem is not Staff staff
                || StartDatePicker.SelectedDate is not DateTime start
                || EndDatePicker.SelectedDate is not DateTime end)
            {
                new ErrorMaker(inputsAndLabels).MakeError();
                return;
            }

            if (start.Date > end.Date)
            {
                Messages.Display(new Message("The end date must be on or after the start date.", "Invalid Dates"));
                return;
            }

            bool saved = DatabaseDaysOff.Save(staff.id,
                DateOnly.FromDateTime(start), DateOnly.FromDateTime(end), ReasonBox.Text);
            Messages.Display(saved
                ? new Message("Requested day(s) off", "Request made!")
                : new Message("That staff member is no longer in the database.", "Staff Not Found"));
        }

        private void CancelBtnClick(object sender, RoutedEventArgs e)
        {
            GetPageInputsAndLabels().ResetAll();
        }
    }
}
