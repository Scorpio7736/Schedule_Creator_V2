using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.ExtensionMethods;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;
using System.Windows;
using System.Windows.Controls;

namespace Schedule_Creator_V2
{
    public partial class Add_Avail : Page
    {
        internal Action? ReturnToStaff { get; set; }
        private const string SelectionHint = "Existing availability will load automatically after selecting a staff member.";

        public Add_Avail() : this(null)
        {
        }

        internal Add_Avail(AvailabilityPrefill? draft, RemoveStaffSelection? profile = null)
        {
            InitializeComponent();
            var staff = DatabaseRead.ReadStaff();
            StaffComboBox.ItemsSource = staff;
            if (profile is not null)
            {
                StaffComboBox.SelectedItem = profile.Resolve(staff);
                StaffPicker.Visibility = Visibility.Collapsed;
                return;
            }

            if (draft is null)
            {
                return;
            }

            var matches = staff.Where(member => draft.Staff.StaffId is int id
                ? member.id == id
                : string.Equals(member.displayName, draft.Staff.Name, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
            var selected = matches.Count switch
            {
                1 => matches[0],
                0 => throw new KeyNotFoundException($"No staff member found for {draft.Staff.Name ?? $"ID {draft.Staff.StaffId}"}."),
                _ => throw new KeyNotFoundException($"Multiple staff members match '{draft.Staff.Name}'. Use --staff-id.")
            };

            StaffComboBox.SelectionChanged -= FillGrid;
            StaffComboBox.SelectedItem = selected;
            StaffComboBox.SelectionChanged += FillGrid;
            UpdateHeading(selected);

            if (draft.Action == "add-to")
            {
                MakeNewRows(DatabaseRead.ReadAvailByID(selected.id));
            }

            MakeNewRows(draft.Ranges.Select(range => new Availability(selected.id, range.Day, range.Start, range.End)));
            AvailabilityStatus.Text = draft.Action == "reset"
                ? "Availability is empty in this draft. Select Save Availability to clear all saved ranges."
                : "Review the drafted ranges, then select Save Availability to apply them.";
        }

        private void FillGrid(object sender, RoutedEventArgs e)
        {
            AvailabilityStatus.Text = SelectionHint;
            AvailGrid.Items.Clear();
            var staff = StaffComboBox.SelectedItem as Staff;
            UpdateHeading(staff);
            if (staff is null)
            {
                return;
            }

            var availabilities = DatabaseRead.ReadAvailByID(staff.id);
            if (availabilities.Count > 0)
            {
                MakeNewRows(availabilities);
            }
            else
            {
                MakeNewRow();
            }
        }

        private void UpdateHeading(Staff? staff) =>
            AvailabilityHeading.Text = staff is null ? "Staff Availability" : $"Edit Availability for {staff.displayName}";

        private void MakeNewRows(IEnumerable<Availability> availabilities)
        {
            foreach (Availability avail in availabilities)
            {
                AvailGrid.Items.Add(new AvailRow(avail));
            }
        }

        private void MakeNewRow(object? sender = null, RoutedEventArgs? e = null)
        {
            AvailGrid.Items.Add(new AvailRow());
        }

        private void RemoveRow(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn)
            {
                return;
            }

            int index = AvailGrid.GetRowIndexFromButton(btn);
            if (index >= 0 && index < AvailGrid.Items.Count && AvailGrid.Items.Count > 1)
            {
                AvailGrid.Items.RemoveAt(index);
            }
        }

        private void Save_Btn_Click(object sender, RoutedEventArgs e)
        {
            if (StaffComboBox.SelectedItem is not Staff staff)
            {
                Messages.Display(new Message("Select a staff member first.", "Availability"));
                return;
            }

            var ranges = new List<Availability>();
            foreach (var item in AvailGrid.Items.OfType<AvailRow>())
            {
                if (item.dayOfTheWeek.SelectedItem is not DayOfWeek day
                    || item.startTimePicker.Value is not DateTime start
                    || item.endTimePicker.Value is not DateTime end)
                {
                    Messages.Display(new Error(1000, "Null Value Error"));
                    return;
                }

                ranges.Add(new Availability(staff.id, day,
                    new TimeOnly(start.Hour, start.Minute), new TimeOnly(end.Hour, end.Minute)));
            }

            if (!DatabaseAvailability.Save(staff.id, clearExisting: true, ranges))
            {
                Messages.Display(new Message("That staff member is no longer in the database.", "Staff Not Found"));
                return;
            }

            AvailabilityStatus.Text = SelectionHint;
            Messages.Display(new Message("All availability data for this staff member has been saved.", "Availability Saved"));
            ReturnToStaff?.Invoke();
        }

        private void Clear_Btn_Click(object sender, RoutedEventArgs e)
        {
            if (StaffComboBox.SelectedItem is not Staff staff)
            {
                Messages.Display(new Message("Select a staff member first.", "Availability"));
                return;
            }

            DatabaseDelete.DeleteAllAvailability(staff.id);
            Messages.Display(new Message("All saved availability data for this staff member has been cleared.", "Availability Reset"));
            if (ReturnToStaff is { } close)
            {
                close();
                return;
            }

            Cancel_Btn_Click();
        }

        private void Cancel_Btn_Click(object? sender = null, RoutedEventArgs? e = null)
        {
            AvailabilityStatus.Text = SelectionHint;
            AvailGrid.Items.Clear();
            MakeNewRow();
        }
    }
}
