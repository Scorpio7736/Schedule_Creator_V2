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
        public Remove_Staff() : this(null)
        {
        }

        internal Remove_Staff(RemoveStaffSelection? selection)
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
        }

        private PageInputsAndLabels GetInputsAndLabels()
        {
            List<PageInput> inputs = new List<PageInput>()
                {
                    new PageInput(StaffSelector, "Selected Staff"),
                    new PageInput(ConfirmDeleteCheckBox, "Confirm Deletion Box")
                };

            List<Label> labels = new List<Label>()
                {
                    StaffSelectorLabel,
                    ConformationLabel
                };

            return new PageInputsAndLabels(inputs, labels);
        }


        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            GetInputsAndLabels().ResetAll();
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            PageInputsAndLabels inputsAndLabels = GetInputsAndLabels();
            inputsAndLabels.ResetLabels();

            if (inputsAndLabels.CheckIfNulls())
            {
                bool removed = DatabaseDelete.DeleteAllByID(((Staff)StaffSelector.SelectedItem).id);
                Messages.Display(removed
                    ? new Message("We are sad to see you leave :(", "Staff Deleted")
                    : new Message("That staff member is no longer in the database.", "Staff Not Found"));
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
