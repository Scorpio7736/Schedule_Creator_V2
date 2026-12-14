using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Services;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;
using System.Windows;
using System.Windows.Controls;

namespace Schedule_Creator_V2
{
    /// <summary>
    /// Interaction logic for Add_Belay_Cert.xaml
    /// </summary>
    public partial class Add_Belay_Cert : Page
    {
        internal Action? ReturnToStaff { get; set; }
        public Add_Belay_Cert() : this(null)
        {
        }

        internal Add_Belay_Cert(BelayCertificationDraft? draft, RemoveStaffSelection? profile = null)
        {
            InitializeComponent();
            var staff = DatabaseRead.ReadStaff();
            StaffSelector.ItemsSource = staff;
            if (profile is not null)
            {
                var selected = profile.Resolve(staff);
                StaffSelector.SelectedItem = selected;
                StaffSelector.IsEnabled = false;
                StaffPicker.Visibility = Visibility.Collapsed;
                CertDatePicker.SelectedDate = selected.certifiedOn?.ToDateTime(TimeOnly.MinValue);
                ExpireDatePicker.SelectedDate = selected.expiresOn?.ToDateTime(TimeOnly.MinValue);
                return;
            }

            if (draft is null)
            {
                return;
            }

            StaffSelector.SelectedItem = draft.Staff.Resolve(staff);
            CertDatePicker.SelectedDate = draft.CertifiedOn?.ToDateTime(TimeOnly.MinValue);
            ExpireDatePicker.SelectedDate = draft.ExpiresOn?.ToDateTime(TimeOnly.MinValue);
            string defaultStatus = CertificationStatus.Text;
            CertificationStatus.Text = draft.IsCertified
                ? "Review the dates, then select Save Certification."
                : "Review the selected staff member, then select Remove Certification.";
            StaffSelector.SelectionChanged += (_, _) => CertificationStatus.Text = defaultStatus;
        }

        private void StaffSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            CertificationHeading.Text = StaffSelector.SelectedItem is Staff staff
                ? $"Belay Certification for {staff.displayName}"
                : "Belay Certification";
        }

        private PageInputsAndLabels GetPageInputsAndLabels()
        {
            return new PageInputsAndLabels(
                new List<PageInput>
                {
                    new PageInput(StaffSelector, "Staff Selection"),
                    new PageInput(CertDatePicker, "Certification Date", true),
                    new PageInput(ExpireDatePicker, "Experation Date", true)
                },
                new List<Label>
                {
                    StaffSelectorLabel,
                    CertDatePickerLabel,
                    ExpireDatePickerLabel
                }
                );
        }

        public void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            PageInputsAndLabels inputsAndLabels = GetPageInputsAndLabels();

            if (inputsAndLabels.CheckIfNulls())
            {
                DateOnly startDate;
                DateOnly endDate;

                if (CertDatePicker.SelectedDate == null)
                {
                    startDate = BelayCertificationDraft.DefaultCertifiedOn;
                }
                else
                {
                    startDate = DateOnly.FromDateTime(CertDatePicker.SelectedDate.Value);
                }

                if (ExpireDatePicker.SelectedDate == null)
                {
                    endDate = BelayCertificationDraft.DefaultExpiresOn;
                }
                else
                {
                    endDate = DateOnly.FromDateTime(ExpireDatePicker.SelectedDate.Value);
                }

                if (endDate < startDate)
                {
                    Messages.Display(new Message("The expiration date must be on or after the certification date.", "Invalid Dates"));
                    return;
                }

                bool saved = DatabaseUpdate.UpdateBelayCert(
                    ((Staff)StaffSelector.SelectedItem).id,
                    true,
                    startDate,
                    endDate
                    );


                Messages.Display(saved
                    ? new Message($"Belay certification added from {startDate} - {endDate}", "Belay Cert Added")
                    : new Message("That staff member is no longer in the database.", "Staff Not Found"));
                if (ReturnToStaff is { } close)
                {
                    close();
                    return;
                }
            }
            else
            {
                new ErrorMaker(inputsAndLabels).MakeError();
            }

            inputsAndLabels.ResetAll();
            
        }

        public void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            if (ReturnToStaff is { } close)
            {
                close();
                return;
            }

            GetPageInputsAndLabels().ResetAll();
        }

        public void RemoveCertButton_Click(object sender, RoutedEventArgs e)
        {
            PageInputsAndLabels inputsAndLabels = GetPageInputsAndLabels(); 

            if (inputsAndLabels.CheckIfNulls())
            {
                bool removed = DatabaseUpdate.UpdateBelayCert(((Staff)StaffSelector.SelectedItem).id, false);
                Messages.Display(removed
                    ? new Message("Belay certification removed", "Belay Cert Removed")
                    : new Message("That staff member is no longer in the database.", "Staff Not Found"));
                if (ReturnToStaff is { } close)
                {
                    close();
                    return;
                }

            }
            else
            {
                new ErrorMaker(inputsAndLabels).MakeError();
            }


            inputsAndLabels.ResetAll();
        }
    }
}
