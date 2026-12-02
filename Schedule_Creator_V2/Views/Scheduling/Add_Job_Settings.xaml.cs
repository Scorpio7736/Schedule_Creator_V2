using Schedule_Creator_V2.ExtensionMethods;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.Services.Database;
using System.Windows;
using System.Windows.Controls;

namespace Schedule_Creator_V2
{
    public partial class Add_Job_Settings : Page
    {
        private const string DefaultHint = "Add one row for each operating day and select its opening and closing time.";

        public Add_Job_Settings() : this(null)
        {
        }

        internal Add_Job_Settings(JobHoursDraft? draft)
        {
            InitializeComponent();

            var settings = draft?.Action == "reset" ? [] : DatabaseRead.ReadJobSettings();
            if (draft is not null)
            {
                settings = settings
                    .Where(row => !draft.Days.Contains(row.dayOfWeek)
                        && !draft.Hours.Any(change => change.dayOfWeek == row.dayOfWeek))
                    .Concat(draft.Hours).OrderBy(row => row.dayOfWeek).ToList();
                JobHoursStatus.Text = settings.Count == 0
                    ? "No operating hours in this draft. Save to clear all saved hours."
                    : "Review the drafted operating hours before saving.";
            }

            foreach (var setting in settings)
            {
                JobSettingsGrid.Items.Add(new JobSettingsRow(setting));
            }

            if (settings.Count == 0 && draft is null)
            {
                MakeNewRow();
            }
        }

        public void MakeNewRow(object? sender = null, RoutedEventArgs? e = null)
        {
            JobSettingsGrid.Items.Add(new JobSettingsRow());
        }

        private void RemoveAll_Click(object sender, RoutedEventArgs e)
        {
            DatabaseJobHours.Save([], [], replaceAll: true);
            CancelButton_Click();
            Messages.Display(new Message("All Job Settings have been deleted.", "All Settings Deleted!"));
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var settings = new List<JobSettings>();
            var days = new HashSet<DayOfWeek>();
            foreach (var item in JobSettingsGrid.Items.OfType<JobSettingsRow>())
            {
                if (item.dayOfTheWeek.SelectedItem is not DayOfWeek day
                    || item.startTimePicker.Value is not DateTime start
                    || item.endTimePicker.Value is not DateTime end)
                {
                    Messages.Display(new Error(1000, "Complete each operating-hours row before saving."));
                    return;
                }

                if (!days.Add(day))
                {
                    Messages.Display(new Error(1000, "Enter only one operating-hours row per day."));
                    return;
                }

                settings.Add(new JobSettings(day, new TimeOnly(start.Hour, start.Minute), new TimeOnly(end.Hour, end.Minute)));
            }

            DatabaseJobHours.Save(settings, [], replaceAll: true);
            JobHoursStatus.Text = DefaultHint;
            Messages.Display(new Message("Job Settings have been saved successfully.", "Settings Saved!"));
        }

        private void CancelButton_Click(object? sender = null, RoutedEventArgs? e = null)
        {
            JobSettingsGrid.Items.Clear();
            JobHoursStatus.Text = DefaultHint;
            MakeNewRow();
        }

        public void RemoveRow(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn)
            {
                return;
            }

            int index = JobSettingsGrid.GetRowIndexFromButton(btn);
            if (index >= 0 && index < JobSettingsGrid.Items.Count && JobSettingsGrid.Items.Count > 1)
            {
                JobSettingsGrid.Items.RemoveAt(index);
            }
        }
    }
}
