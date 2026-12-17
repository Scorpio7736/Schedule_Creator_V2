using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;

namespace Schedule_Creator_V2
{
    /// <summary>
    /// Interaction logic for View_Staff.xaml
    /// </summary>
    public partial class View_Staff : Page
    {
        private int? returnStaffId;

        public View_Staff() : this(null)
        {
        }

        internal View_Staff(RemoveStaffSelection? selection, bool loadDirectory = true, string? search = null)
        {
            InitializeComponent();
            if (!loadDirectory)
            {
                return;
            }

            StaffSearch.Text = search ?? string.Empty;
            var staff = LoadDirectory();
            if (selection is not null)
            {
                StaffSelector.SelectedItem = selection.Resolve(staff);
            }
        }

        private List<Staff> LoadDirectory()
        {
            var staff = DatabaseRead.ReadStaff().OrderBy(person => person.displayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(person => person.id).ToList();
            StaffSelector.ItemsSource = new ListCollectionView(staff);
            ApplySearch();
            return staff;
        }

        private void StaffSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplySearch();

        private void ApplySearch()
        {
            if (StaffSelector?.ItemsSource is ListCollectionView view)
            {
                string query = StaffSearch.Text.Trim();
                view.Filter = item => item is Staff person && person.MatchesDirectorySearch(query);
                StaffMatchStatus.Text = view.Count == 1 ? "1 staff member" : $"{view.Count} staff members";
                EmptyHeading.Text = view.IsEmpty
                    ? (query.Length == 0 ? "No staff yet" : "No matching staff")
                    : "Select a staff member";
                EmptyDescription.Text = view.IsEmpty
                    ? (query.Length == 0 ? "Choose New Staff to add your first staff member." : "Try another name, email, or position.")
                    : "Choose a name to view their profile and manage their availability or certification.";
            }
        }

        private void ClearStaffSearch_Click(object sender, RoutedEventArgs e)
        {
            StaffSearch.Clear();
            StaffSearch.Focus();
        }

        private void StaffPage_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (DirectoryView.Visibility == Visibility.Visible && e.Key == Key.F
                && Keyboard.Modifiers == ModifierKeys.Control)
            {
                StaffSearch.Focus();
                StaffSearch.SelectAll();
                e.Handled = true;
            }
        }

        private void StaffSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is not (Key.Enter or Key.Down) || StaffSelector.Items.IsEmpty)
            {
                return;
            }

            if (StaffSelector.SelectedIndex < 0)
            {
                StaffSelector.SelectedIndex = 0;
            }
            StaffSelector.ScrollIntoView(StaffSelector.SelectedItem);
            StaffSelector.UpdateLayout();
            (StaffSelector.ItemContainerGenerator.ContainerFromItem(StaffSelector.SelectedItem)
                as ListBoxItem)?.Focus();
            e.Handled = true;
        }

        internal static View_Staff WithEditor(Page editor)
        {
            var directory = new View_Staff(null, loadDirectory: false);
            directory.OpenEditor(editor);
            return directory;
        }

        private void OpenEditor(Page page)
        {
            returnStaffId = (StaffSelector.SelectedItem as Staff)?.id;
            switch (page)
            {
                case Add_Staff editor: editor.ReturnToStaff = CloseEditor; break;
                case Edit_Staff editor: editor.ReturnToStaff = CloseEditor; break;
                case Remove_Staff editor: editor.ReturnToStaff = CloseEditor; break;
                case Add_Avail editor: editor.ReturnToStaff = CloseEditor; break;
                case Add_Belay_Cert editor: editor.ReturnToStaff = CloseEditor; break;
            }

            DirectoryView.Visibility = Visibility.Collapsed;
            EditorView.Visibility = Visibility.Visible;
            EditorHost.Content = new Frame
            {
                NavigationUIVisibility = NavigationUIVisibility.Hidden,
                JournalOwnership = JournalOwnership.OwnsJournal,
                Content = page
            };
            BackToStaffButton.Focus();
        }

        private void CloseEditor()
        {
            // Reselect the staff member so the profile reloads even when only availability changed.
            StaffSelector.SelectedItem = null;
            var staff = LoadDirectory();
            var selected = staff.FirstOrDefault(person => person.id == returnStaffId);
            if (selected is not null && !StaffSelector.Items.Contains(selected))
            {
                StaffSearch.Clear();
            }
            StaffSelector.SelectedItem = selected;
            EditorHost.Content = null;
            EditorView.Visibility = Visibility.Collapsed;
            DirectoryView.Visibility = Visibility.Visible;
            StaffSearch.Focus();
        }

        private void BackToStaff_Click(object sender, RoutedEventArgs e) => CloseEditor();

        private void NewStaff_Click(object sender, RoutedEventArgs e) => OpenEditor(new Add_Staff());

        private void EditProfile_Click(object sender, RoutedEventArgs e)
        {
            if (StaffSelector.SelectedItem is Staff person)
            {
                OpenEditor(new Edit_Staff(new EditStaffPrefill(person.id, new(null, null, null, null, null)),
                    lockStaff: true));
            }
        }

        private void Availability_Click(object sender, RoutedEventArgs e)
        {
            if (StaffSelector.SelectedItem is Staff person)
            {
                OpenEditor(new Add_Avail(null, new RemoveStaffSelection(person.id, null)));
            }
        }

        private void Certification_Click(object sender, RoutedEventArgs e)
        {
            if (StaffSelector.SelectedItem is Staff person)
            {
                OpenEditor(new Add_Belay_Cert(null, new RemoveStaffSelection(person.id, null)));
            }
        }

        private void RemoveStaff_Click(object sender, RoutedEventArgs e)
        {
            if (StaffSelector.SelectedItem is Staff person)
            {
                OpenEditor(new Remove_Staff(new RemoveStaffSelection(person.id, null), lockStaff: true));
            }
        }

        private void DisplayData(Staff staff, List<Availability> availability)
        {
            ProfileName.Text = string.Join(" ", new[] { staff.fName, staff.mName, staff.lName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            ProfileRole.Text = staff.displayPosition;
            ProfilePositionIcon.Text = staff.position switch
            {
                Positions.Program_Coordinator => "\uE787", // Calendar
                Positions.Graduate_Assistant => "\uE7BE", // Education
                Positions.Lead_Supervisor or Positions.Shift_Lead or Positions.Lead_Route_Setter => string.Empty,
                Positions.Attendant => "\uE77B", // Contact
                Positions.SUB => "\uE8AB", // Switch
                _ => "\uE897" // Help
            };
            ProfilePositionOutline.Data = staff.position switch
            {
                Positions.Lead_Supervisor => (Geometry)Resources["ThreePersonIcon"],
                Positions.Shift_Lead => (Geometry)Resources["TwoPersonIcon"],
                Positions.Lead_Route_Setter => (Geometry)Resources["RouteSetterToolIcon"],
                _ => null
            };
            EmailText.Text = string.IsNullOrWhiteSpace(staff.email) ? "No email saved" : staff.email;

            bool expired = staff.isBelayCertified && staff.expiresOn is DateOnly expiry
                && expiry < DateOnly.FromDateTime(DateTime.Today);
            IsCertText.Text = expired ? "Expired" : staff.isBelayCertified ? "Certified" : "Not certified";
            IsCertText.Foreground = expired ? Brushes.Firebrick : staff.isBelayCertified ? Brushes.DarkGreen : Brushes.DimGray;
            var dates = new List<string>();
            if (staff.isBelayCertified && staff.certifiedOn is DateOnly certifiedOn)
            {
                dates.Add($"Issued {certifiedOn:d}");
            }
            if (staff.isBelayCertified && staff.expiresOn is DateOnly expiresOn)
            {
                dates.Add($"{(expired ? "Expired" : "Expires")} {expiresOn:d}");
            }
            CertDates.Text = string.Join(" · ", dates);
            CertDates.Visibility = dates.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            var rows = availability.GroupBy(range => range.dayOfTheWeek)
                .OrderBy(day => ((int)day.Key + 6) % 7)
                .Select(day => new ViewStaffRow(day.Key, string.Join(", ", day.OrderBy(range => range.startTime)
                    .Select(range => $"{range.startTime:t}–{range.endTime:t}"))))
                .ToArray();
            AvailabilityRows.ItemsSource = rows;
            AvailabilityRows.Visibility = rows.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            NoAvailabilityText.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void StaffSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (StaffSelector.SelectedItem is Staff person)
            {
                DisplayData(person, DatabaseRead.ReadAvailForStaffByID(person.id));
                StaffProfile.Visibility = Visibility.Visible;
                ProfilePlaceholder.Visibility = Visibility.Collapsed;
            }
            else
            {
                StaffProfile.Visibility = Visibility.Collapsed;
                ProfilePlaceholder.Visibility = Visibility.Visible;
            }
        }
    }
}
