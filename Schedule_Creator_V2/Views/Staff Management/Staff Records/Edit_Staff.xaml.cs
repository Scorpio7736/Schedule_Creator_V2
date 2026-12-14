using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.Services.Database;
using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace Schedule_Creator_V2
{
    /// <summary>
    /// Interaction logic for Edit_Staff.xaml
    /// </summary>
    public partial class Edit_Staff : Page
    {
        internal Action? ReturnToStaff { get; set; }
        
        public Edit_Staff() : this(null)
        {
        }

        internal Edit_Staff(EditStaffPrefill? edit, bool lockStaff = false)
        {
            InitializeComponent();
            JobPositionComboBox.ItemsSource = Enum.GetValues<Positions>();
            FillStaffSelector();

            if (edit is null)
            {
                return;
            }

            var staff = StaffSelector.Items.OfType<Staff>().FirstOrDefault(item => item.id == edit.StaffId)
                ?? throw new KeyNotFoundException($"No staff member found with ID {edit.StaffId}.");
            StaffSelector.SelectedItem = staff;
            StaffPicker.Visibility = lockStaff ? Visibility.Collapsed : Visibility.Visible;

            FirstNameBox.Text = edit.Changes.FirstName ?? staff.fName;
            MiddleNameBox.Text = edit.Changes.MiddleName ?? staff.mName;
            LastNameBox.Text = edit.Changes.LastName ?? staff.lName;
            JobPositionComboBox.SelectedItem = edit.Changes.Position ?? staff.position;
            StudentEmailBox.Text = edit.Changes.Email ?? staff.email;
        }
        private PageInputsAndLabels GetInputsAndLabels()
        {
            List<PageInput> inputs = new List<PageInput>()
                {
                    new PageInput(StaffSelector, "Staff Member Selection"),
                    new PageInput(FirstNameBox, "First Name"),
                    new PageInput(MiddleNameBox, "Middle Name", true), // true for exclusion
                    new PageInput(LastNameBox, "Last Name"),
                    new PageInput(JobPositionComboBox, "Job Position"),
                    new PageInput(StudentEmailBox, "Student Email")
                };

            List<Label> labels = new List<Label>()
                {
                    Staff_Member_Label,
                    FirstNameLabel,
                    MiddleNameLabel,
                    LastNameLabel,
                    Job_Position_Label,
                    Staff_Email_Label
                };

            return new PageInputsAndLabels(inputs, labels);
        }

        private void FillStaffSelector()
        {
            StaffSelector.ItemsSource = DatabaseRead.ReadStaff();
        }

        private void StaffSelected(object sender, EventArgs e)
        {
            var selectedStaff = StaffSelector.SelectedItem as Staff;
            EditStaffHeading.Text = selectedStaff is null ? "Edit Staff Member" : $"Edit {selectedStaff.displayName}";
            if (selectedStaff is not null)
            {
                FirstNameBox.Text = selectedStaff.fName;
                MiddleNameBox.Text = selectedStaff.mName;
                LastNameBox.Text = selectedStaff.lName;
                JobPositionComboBox.SelectedItem = selectedStaff.position;
                StudentEmailBox.Text = selectedStaff.email;
            }
        }


        private void EditEmployee_Click(object sender, RoutedEventArgs e)
        {
            PageInputsAndLabels pageInputsAndLabels = GetInputsAndLabels();

            if (pageInputsAndLabels.CheckIfNulls())
            {
                Staff oldStaff = (Staff)StaffSelector.SelectedItem;

                bool saved = DatabaseUpdate.UpdateStaffFields(
                    oldStaff.id,
                    FirstNameBox.Text,
                    MiddleNameBox.Text,
                    LastNameBox.Text,
                    (Positions)JobPositionComboBox.SelectedItem,
                    StudentEmailBox.Text
                );

                Messages.Display(saved
                    ? new Message("Staff edit complete!", "Update complete")
                    : new Message("That staff member is no longer in the database.", "Staff Not Found"));
                if (ReturnToStaff is { } close)
                {
                    close();
                    return;
                }

                FillStaffSelector();

                foreach (Staff staff in (List<Staff>)StaffSelector.ItemsSource)
                {
                    if (staff.id == oldStaff.id)
                    {
                        StaffSelector.SelectedItem = staff;
                        break;
                    }
                }

            }
            else
            {
                new ErrorMaker(pageInputsAndLabels).MakeError();
            }
        }



        private void cancelBtn_Click(object sender, RoutedEventArgs e)
        {
            ReturnToStaff?.Invoke();
        }
        private void DeleteImage_Click(object sender, RoutedEventArgs e)
        {
            
        }

        private void UploadImage_Click(Object sender, RoutedEventArgs e)
        {

        }


    }
}
