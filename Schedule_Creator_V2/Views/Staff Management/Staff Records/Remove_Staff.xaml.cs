using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;
using System.Windows;
using System.Windows.Controls;

namespace Schedule_Creator_V2
{
    /// <summary>
    /// Interaction logic for Remove_Staff.xaml
    /// </summary>
    public partial class Remove_Staff : Page
    {
        internal Action? ReturnToStaff { get; set; }
        public Remove_Staff() : this(null)
        {
        }

        internal Remove_Staff(RemoveStaffSelection? selection, bool lockStaff = false)
        {
            InitializeComponent();
            var staff = DatabaseRead.ReadStaff();
            StaffSelector.ItemsSource = staff;
            if (selection is null)
            {
                return;
            }

            var matches = staff.Where(member => selection.StaffId is int id
                ? member.id == id
                : string.Equals(member.displayName, selection.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            StaffSelector.SelectedItem = matches.Count switch
            {
                1 => matches[0],
                0 => throw new KeyNotFoundException($"No staff member found for {selection.Name ?? $"ID {selection.StaffId}"}."),
                _ => throw new KeyNotFoundException($"Multiple staff members match '{selection.Name}'. Use --staff-id.")
            };
            StaffSelector.IsEnabled = !lockStaff;
            StaffPicker.Visibility = lockStaff ? Visibility.Collapsed : Visibility.Visible;
        }

        private void StaffSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            RemovalHeading.Text = StaffSelector.SelectedItem is Staff staff
                ? $"Remove {staff.displayName}"
                : "Remove Staff Member";
        }

        private PageInputsAndLabels GetInputsAndLabels()
        {
            List<PageInput> inputs = new List<PageInput>()
                {
                    new PageInput(StaffSelector, "Selected Staff")
                };

            List<Label> labels = new List<Label>()
                {
                    StaffSelectorLabel
                };

            return new PageInputsAndLabels(inputs, labels);
        }


        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (ReturnToStaff is { } close)
            {
                close();
                return;
            }

            GetInputsAndLabels().ResetAll();
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            PageInputsAndLabels inputsAndLabels = GetInputsAndLabels();
            inputsAndLabels.ResetLabels();

            if (StaffSelector.SelectedItem is Staff staff)
            {
                if (!DeletionConfirmation.Session.ConfirmStaff(() => DeletionConfirmation.Show(
                    Window.GetWindow(this), "Remove Staff",
                    $"Permanently remove {staff.displayName} and their related records?", "Remove")))
                {
                    return;
                }

                bool removed = DatabaseDelete.DeleteAllByID(staff.id);
                Messages.Display(removed
                    ? new Message("We are sad to see you leave :(", "Staff Deleted")
                    : new Message("That staff member is no longer in the database.", "Staff Not Found"));
                if (ReturnToStaff is { } close)
                {
                    close();
                    return;
                }
                inputsAndLabels.ResetAll();
                StaffSelector.ItemsSource = DatabaseRead.ReadStaff();
            }
            else
            {
                new ErrorMaker(inputsAndLabels).MakeError();
            }
        }
    }
}
