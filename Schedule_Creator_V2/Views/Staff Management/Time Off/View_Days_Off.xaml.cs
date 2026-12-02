using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;
using System.Windows;
using System.Windows.Controls;

namespace Schedule_Creator_V2
{
    public partial class View_Days_Off : Page
    {
        public View_Days_Off() : this(null)
        {
        }

        internal View_Days_Off(DaysOffFilter? filter)
        {
            InitializeComponent();
            var staff = DatabaseRead.ReadStaff();
            DaysOffComboBox.ItemsSource = staff;
            if (filter?.Staff is { } selector)
            {
                DaysOffComboBox.SelectedItem = selector.Resolve(staff);
            }
            else if (filter?.Date is DateOnly date)
            {
                DaysOffDatePicker.SelectedDate = date.ToDateTime(TimeOnly.MinValue);
            }
        }

        private void FillDateGrid(object sender, RoutedEventArgs e)
        {
            if (DaysOffDatePicker.SelectedDate is DateTime date)
            {
                DaysOffComboBox.SelectedItem = null;
                DaysOffDataGrid.ItemsSource = DatabaseDaysOff.Read(null, DateOnly.FromDateTime(date));
            }
            else if (DaysOffComboBox.SelectedItem is null)
            {
                DaysOffDataGrid.ItemsSource = null;
            }
        }

        private void FillComboGrid(object sender, RoutedEventArgs e)
        {
            if (DaysOffComboBox.SelectedItem is Staff staff)
            {
                DaysOffDatePicker.SelectedDate = null;
                DaysOffDataGrid.ItemsSource = DatabaseDaysOff.Read(staff.id, null);
            }
            else if (DaysOffDatePicker.SelectedDate is null)
            {
                DaysOffDataGrid.ItemsSource = null;
            }
        }
    }
}
