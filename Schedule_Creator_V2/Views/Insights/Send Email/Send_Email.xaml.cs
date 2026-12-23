using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Models.Constants;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Database;
using Schedule_Creator_V2.Services.Email;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net.Mail;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Schedule_Creator_V2
{
    public partial class Send_Email : Page
    {
        private EmailType? currentEmailType;
        private List<EmailRecipientSelection> shownRecipients = [];
        private bool availabilityLoadFailed;
        public ObservableCollection<MassEmailRecipient> MassRecipients { get; } = new();

        public sealed class MassEmailRecipient
        {
            public string Email { get; set; } = "";
            public string FirstName { get; set; } = "";
        }

        private bool IsMassEmail => RecipientModeSelector.SelectedIndex == 1;

        private void UpdateRecipientMode()
        {
            StaffRecipientActions.Visibility = IsMassEmail ? Visibility.Collapsed : Visibility.Visible;
            StaffListBox.Visibility = StaffRecipientActions.Visibility;
            MassRecipientPanel.Visibility = IsMassEmail ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RecipientMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
            {
                UpdateRecipientMode();
            }
        }

        private void AddMassRecipient_Click(object sender, RoutedEventArgs e)
        {
            var recipient = new MassEmailRecipient();
            MassRecipients.Add(recipient);
            MassRecipientGrid.SelectedItem = recipient;
            MassRecipientGrid.ScrollIntoView(recipient);
            MassRecipientGrid.Focus();
            MassRecipientGrid.CurrentCell = new DataGridCellInfo(recipient, MassRecipientGrid.Columns[0]);
            MassRecipientGrid.BeginEdit();
        }

        private void RemoveMassRecipient_Click(object sender, RoutedEventArgs e)
        {
            if (MassRecipientGrid.SelectedItem is MassEmailRecipient recipient)
            {
                MassRecipients.Remove(recipient);
            }
        }

        private static EmailType PersonalizeGreeting(EmailType email, string firstName)
        {
            string greeting = $"Hello {firstName},";
            var inputs = email.inputs.ToList();
            int bodyIndex = inputs.FindIndex(input => input is CustomBodyInputs);
            if (bodyIndex >= 0 && inputs[bodyIndex] is CustomBodyInputs body)
            {
                inputs[bodyIndex] = body with { RecipientGreeting = greeting };
            }
            else
            {
                inputs.Add(new CustomBodyInputs(greeting, ""));
            }

            return email with { inputs = inputs };
        }


        // =========================================================
        // PUBLIC DATA
        // =========================================================

        public List<EmailRecipientSelection>
            RecipientSelections
        {
            get;
            private set;
        }

        public List<EmailType>
            EmailTypes
        {
            get;
            private set;
        }


        // =========================================================
        // CONSTRUCTOR
        // =========================================================

        public Send_Email() : this(null)
        {
        }

        public Send_Email(IEnumerable<int>? preselectedStaffIds)
            : this(preselectedStaffIds, null)
        {
        }

        internal Send_Email(IEnumerable<int>? preselectedStaffIds, CustomEmailDraft? draft,
            string? availabilityFilter = null)
        {
            InitializeComponent();
            EmailThemeComboBox.ItemsSource = EmailThemeService.CustomThemes;
            EmailThemeComboBox.SelectedItem = EmailThemeService.FindCustomTheme(draft?.Theme) ?? EmailThemeService.CustomThemes[0];
            AddHandler(Expander.ExpandedEvent, new RoutedEventHandler(EmailSectionExpansionChanged));
            AddHandler(Expander.CollapsedEvent, new RoutedEventHandler(EmailSectionExpansionChanged));

            RecipientSelections =
                LoadStaffSafely()
                    .Select(staff =>
                        new EmailRecipientSelection(
                            staff))
                    .ToList();

            if (preselectedStaffIds is not null)
            {
                HashSet<int> selectedIds = new(preselectedStaffIds);
                foreach (EmailRecipientSelection recipient in RecipientSelections)
                {
                    recipient.IsTo = selectedIds.Contains(recipient.Staff.id);
                }
            }

            EmailTypes =
                EmailTypeService
                    .CreateEmailTypes();

            if (draft is not null)
            {
                var (to, cc) = CustomEmailDraftService.ResolveRecipients(
                    draft, RecipientSelections.Select(recipient => recipient.Staff));
                RecipientSelections.AddRange(to.Concat(cc).Where(staff => staff.id < 0)
                    .Select(staff => new EmailRecipientSelection(staff)));
                var toIds = to.Select(staff => staff.id).ToHashSet();
                var ccIds = cc.Select(staff => staff.id).ToHashSet();
                foreach (var recipient in RecipientSelections)
                {
                    recipient.IsTo = toIds.Contains(recipient.Staff.id);
                    recipient.IsCc = ccIds.Contains(recipient.Staff.id);
                }
            }

            DataContext =
                this;

            foreach (var recipient in RecipientSelections)
            {
                recipient.PropertyChanged += (_, _) => UpdateRecipientSummary();
            }

            AvailabilityFilter.ItemsSource = new[] { "All staff" }.Concat(NavigationProtocol.AvailableStaffEmailFilters);
            AvailabilityFilter.SelectedItem = availabilityFilter ?? draft?.AvailabilityFilter ?? "All staff";

            EmailSectionManagerBorder.Visibility =
                Visibility.Collapsed;

            EmailInputFormService
                .ShowNoEmailTypeSelectedMessage(
                    EmailInputFieldsPanel);

            if (draft is not null)
            {
                currentEmailType = CustomEmailDraftService.Apply(
                    EmailTypes.Single(type => type.displayName == draft.Template), draft,
                    RecipientSelections.Select(recipient => recipient.Staff));
                if (draft.Appearance?.GetValueOrDefault("--header-image") is { } headerImage)
                {
                    EmailInputFormService.RegisterPrefilledImage(currentEmailType.inputs.OfType<CustomHeaderInputs>().Single(),
                        nameof(CustomHeaderInputs.HeaderImageUrl), headerImage, EmailImageSources.Default_HeaderImage);
                }

                if (draft.Appearance?.GetValueOrDefault("--footer-image") is { } footerImage)
                {
                    EmailInputFormService.RegisterPrefilledImage(currentEmailType.inputs.OfType<CustomFooterInputs>().Single(),
                        nameof(CustomFooterInputs.FooterLogoSource), footerImage, EmailImageSources.Default_FooterImage);
                }

                if (draft.Schedule?.Name is { } scheduleName)
                {
                    EmailInputFormService.RegisterGeneratedScheduleImage(
                        currentEmailType.inputs.OfType<CustomImageInputs>().Single(), scheduleName);
                }

                if (draft.MassRecipients is { Length: > 0 } massRecipients)
                {
                    foreach (var recipient in massRecipients)
                    {
                        MassRecipients.Add(new MassEmailRecipient { Email = recipient.Email, FirstName = recipient.FirstName });
                    }

                }

                RecipientModeSelector.SelectedIndex = draft.OpenInMassMode || MassRecipients.Count > 0 ? 1 : 0;
                EmailTypeComboBox.SelectedItem = currentEmailType;
                UpdateRecipientMode();
                RebuildEmailEditor();
                if (draft.ExpandSections is bool expandSections)
                {
                    SetAllEmailSectionsExpanded(expandSections);
                }
            }
        }


        // =========================================================
        // EMAIL TYPE SELECTION
        // =========================================================

        private void EmailTypeComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
            {
                return;
            }

            if (currentEmailType is not null)
            {
                EmailInputFormService
                    .ApplyInputValues(
                        EmailInputFieldsPanel);
            }

            if (EmailTypeComboBox.SelectedItem
                is not EmailType selectedEmailType)
            {
                currentEmailType =
                    null;

                EmailSectionManagerBorder.Visibility =
                    Visibility.Collapsed;

                EmailInputFormService
                    .ShowNoEmailTypeSelectedMessage(
                        EmailInputFieldsPanel);
                RefreshEmailSectionAction();

                return;
            }

            currentEmailType =
                selectedEmailType;

            if (EmailSectionService
                    .CanEditSections(
                        currentEmailType))
            {
                EmailSectionService
                    .EnsureRequiredSections(
                        currentEmailType);
            }

            RebuildEmailEditor();
        }


        // =========================================================
        // EMAIL EDITOR
        // =========================================================

        private void ToggleEmailSections_Click(object sender, RoutedEventArgs e) =>
            SetAllEmailSectionsExpanded(!GetEmailSections().Any(section => section.IsExpanded));

        private void EmailSectionExpansionChanged(object sender, RoutedEventArgs e) =>
            RefreshEmailSectionAction();

        private void RefreshEmailSectionAction()
        {
            var sections = GetEmailSections().ToArray();
            ToggleEmailSectionsButton.IsEnabled = sections.Length > 0;
            ToggleEmailSectionsButton.Content = sections.Any(section => section.IsExpanded)
                ? "Collapse all" : "Expand all";
        }

        private IEnumerable<Expander> GetEmailSections()
        {
            if (EmailSectionManagerBorder.Visibility == Visibility.Visible)
            {
                yield return EmailSectionManagerExpander;
            }

            foreach (var section in EmailInputFieldsPanel.Children.OfType<Border>().Select(card => card.Child).OfType<Expander>())
            {
                yield return section;
            }
        }

        private void SetAllEmailSectionsExpanded(bool isExpanded)
        {
            foreach (var section in GetEmailSections())
            {
                section.IsExpanded = isExpanded;
            }
        }

        private void RebuildEmailEditor()
        {
            if (currentEmailType is null)
            {
                EmailSectionManagerBorder.Visibility =
                    Visibility.Collapsed;

                EmailInputFormService
                    .ShowNoEmailTypeSelectedMessage(
                        EmailInputFieldsPanel);
                RefreshEmailSectionAction();

                return;
            }

            EmailSectionService
                .SortSections(
                    currentEmailType);

            EmailInputFormService
                .BuildEmailInputControls(
                    EmailInputFieldsPanel,
                    currentEmailType,
                    RecipientSelections.Where(recipient => recipient.Staff.id > 0).Select(recipient => recipient.Staff));

            bool canEditSections =
                EmailSectionService
                    .CanEditSections(
                        currentEmailType);

            EmailSectionManagerBorder.Visibility =
                canEditSections
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            EmailThemePanel.Visibility = currentEmailType.displayName == CustomEmailDraftService.TemplateName
                ? Visibility.Visible : Visibility.Collapsed;

            if (canEditSections)
            {
                RefreshSectionManager();
            }
            else
            {
                EmailSectionComboBox.ItemsSource =
                    null;

                RemoveEmailSectionComboBox.ItemsSource =
                    null;

                AddEmailSectionButton.IsEnabled =
                    false;

                RemoveEmailSectionButton.IsEnabled =
                    false;
            }

            RefreshEmailSectionAction();
        }


        // =========================================================
        // CUSTOM EMAIL SECTION MANAGER
        // =========================================================

        private void RefreshSectionManager()
        {
            if (currentEmailType is null ||
                !EmailSectionService
                    .CanEditSections(
                        currentEmailType))
            {
                EmailSectionComboBox.ItemsSource =
                    null;

                RemoveEmailSectionComboBox.ItemsSource =
                    null;

                AddEmailSectionButton.IsEnabled =
                    false;

                RemoveEmailSectionButton.IsEnabled =
                    false;

                return;
            }

            IReadOnlyList<EmailSectionOption>
                availableSections =
                    EmailSectionService
                        .GetAvailableSections(
                            currentEmailType);

            EmailSectionComboBox.ItemsSource =
                availableSections;

            EmailSectionComboBox.SelectedIndex =
                availableSections.Count > 0
                    ? 0
                    : -1;

            AddEmailSectionButton.IsEnabled =
                availableSections.Count > 0;

            IReadOnlyList<ActiveEmailSection>
                removableSections =
                    EmailSectionService
                        .GetRemovableSections(
                            currentEmailType);

            RemoveEmailSectionComboBox.ItemsSource =
                removableSections;

            RemoveEmailSectionComboBox.SelectedIndex =
                removableSections.Count > 0
                    ? 0
                    : -1;

            RemoveEmailSectionButton.IsEnabled =
                removableSections.Count > 0;
        }


        // =========================================================
        // ADD EMAIL SECTION
        // =========================================================

        private void AddEmailSectionButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (currentEmailType is null ||
                !EmailSectionService
                    .CanEditSections(
                        currentEmailType))
            {
                return;
            }

            if (EmailSectionComboBox.SelectedItem
                is not EmailSectionOption selectedSection)
            {
                return;
            }

            EmailInputFormService
                .ApplyInputValues(
                    EmailInputFieldsPanel);

            bool added =
                EmailSectionService
                    .AddSection(
                        currentEmailType,
                        selectedSection);

            if (!added)
            {
                MessageBox.Show(
                    "That section is already included in this email.",
                    "Section Already Added",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                RefreshSectionManager();

                return;
            }

            RebuildEmailEditor();
        }


        // =========================================================
        // REMOVE EMAIL SECTION
        // =========================================================

        private void RemoveEmailSectionButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (currentEmailType is null ||
                !EmailSectionService
                    .CanEditSections(
                        currentEmailType))
            {
                return;
            }

            if (RemoveEmailSectionComboBox.SelectedItem
                is not ActiveEmailSection selectedSection)
            {
                return;
            }

            EmailInputFormService
                .ApplyInputValues(
                    EmailInputFieldsPanel);

            bool removed =
                EmailSectionService
                    .RemoveSection(
                        currentEmailType,
                        selectedSection.Input);

            if (!removed)
            {
                MessageBox.Show(
                    "Header, body, signature, footer, and " +
                    "email details cannot be removed.",
                    "Required Email Section",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            RebuildEmailEditor();
        }


        // =========================================================
        // RECIPIENT CONTROLS
        // =========================================================

        private void AvailabilityFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (AvailabilityFilter.SelectedItem is not string filter)
            {
                return;
            }

            bool isDay = Enum.TryParse(filter, out DayOfWeek day);
            availabilityLoadFailed = false;
            try
            {
                if (isDay || filter == NavigationProtocol.NoAvailability)
                {
                    var matchingStaff = isDay
                        ? DatabaseRead.ReadStaffAvailOnDay(day)
                        : DatabaseRead.ReadStaffWithNoAvail();
                    var matchingIds = matchingStaff.Select(staff => staff.id).ToHashSet();
                    shownRecipients = RecipientSelections.Where(recipient => matchingIds.Contains(recipient.Staff.id))
                        .ToList();

                    if (isDay)
                    {
                        foreach (var recipient in shownRecipients)
                        {
                            recipient.AvailableTimes = string.Join(", ", DatabaseRead.ReadAvailByID(recipient.Staff.id)
                                .Where(range => range.dayOfTheWeek == day)
                                .OrderBy(range => range.startTime)
                                .Select(range => $"{range.startTime:h:mm tt}–{range.endTime:h:mm tt}"));
                        }
                    }
                }
                else
                {
                    shownRecipients = RecipientSelections;
                }
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceWarning("Could not load staff availability: {0}", exception);
                availabilityLoadFailed = true;
                shownRecipients = [];
            }

            var availableTimesVisibility = isDay ? Visibility.Visible : Visibility.Collapsed;
            bool columnChanged = AvailableTimesColumn.Visibility != availableTimesVisibility;
            bool rowsChanged = StaffListBox.ItemsSource is not List<EmailRecipientSelection> displayedRecipients ||
                !displayedRecipients.SequenceEqual(shownRecipients);

            AvailableTimesColumn.Visibility = availableTimesVisibility;
            if (rowsChanged)
            {
                StaffListBox.ItemsSource = shownRecipients;
            }

            if ((rowsChanged || columnChanged) && StaffListBox.IsVisible && SystemParameters.ClientAreaAnimation)
            {
                StaffListBox.BeginAnimation(OpacityProperty, new DoubleAnimation(0.6, 1, TimeSpan.FromMilliseconds(180))
                {
                    DecelerationRatio = 0.6,
                    FillBehavior = FillBehavior.Stop
                });
            }

            UpdateRecipientSummary();
        }

        private void UpdateRecipientSummary()
        {
            int selected = RecipientSelections.Count(recipient => recipient.IsTo || recipient.IsCc);
            int shownSelected = shownRecipients.Count(recipient => recipient.IsTo || recipient.IsCc);
            string matches = availabilityLoadFailed ? "Availability couldn’t be loaded." : $"{shownRecipients.Count} shown.";
            string outsideFilter = shownSelected < selected ? $" {selected - shownSelected} outside this filter." : "";
            RecipientSummary.Text = $"{matches} {selected} selected.{outsideFilter}";
            SelectShownStaffButton.IsEnabled = shownSelected < shownRecipients.Count;
            ClearStaffSelectionButton.IsEnabled = selected > 0;
        }

        private void SelectShownStaffButton_Click(object sender, RoutedEventArgs e)
        {
            foreach (var recipient in shownRecipients.Where(recipient => !recipient.IsCc))
            {
                recipient.IsTo = true;
            }
        }

        private void ClearStaffSelectionButton_Click(object sender, RoutedEventArgs e)
        {
            foreach (var recipient in RecipientSelections)
            {
                recipient.Clear();
            }
        }


        // =========================================================
        // PREVIEW
        // =========================================================

        private void PreviewEmailButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            bool hasValidData =
                TryGetEmailData(
                    actionDescription:
                        "previewing",

                    out EmailType selectedEmailType,
                    out _,
                    out _);

            if (!hasValidData)
            {
                return;
            }

            if (!EmailValidationService
                    .ValidateRequiredFields(
                        EmailInputFieldsPanel,
                        out string validationMessage))
            {
                MessageBox.Show(
                    validationMessage,
                    "Required Fields Missing",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            try
            {
                EmailInputFormService
                    .ApplyInputValues(
                        EmailInputFieldsPanel);

                ShowDraftPreview(Window.GetWindow(this));
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    "The email preview could not be opened.\n\n" +
                    exception.Message,
                    "Email Preview Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        internal void ShowDraftPreview(Window? owner)
        {
            var email = currentEmailType ?? throw new InvalidOperationException("Select an email type before previewing.");
            if (IsMassEmail && MassRecipients.FirstOrDefault() is { } recipient)
            {
                email = PersonalizeGreeting(email, recipient.FirstName.Trim());
            }

            var preview = new EmailPreviewWindow(EmailContentService.BuildSubject(email), BuildRenderedHtmlBody(email))
            {
                Owner = owner
            };
            preview.Show();
        }


        // =========================================================
        // GENERATE EMAIL
        // =========================================================

        private async void GenerateEmailButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            bool hasValidData =
                TryGetEmailData(
                    actionDescription:
                        "generating",

                    out EmailType selectedEmailType,
                    out List<Staff> toRecipients,
                    out List<Staff> ccRecipients);

            if (!hasValidData)
            {
                return;
            }

            if (!EmailValidationService
                    .ValidateRequiredFields(
                        EmailInputFieldsPanel,
                        out string validationMessage))
            {
                MessageBox.Show(
                    validationMessage,
                    "Required Fields Missing",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            EmailInputFormService
                .ApplyInputValues(
                    EmailInputFieldsPanel);

            Button? generateButton =
                sender as Button;

            bool isMassEmail = IsMassEmail;
            int launchRequests = 0;
            try
            {
                if (generateButton is not null)
                {
                    generateButton.IsEnabled =
                        false;
                }

                string subject =
                    EmailContentService
                        .BuildSubject(
                            selectedEmailType);

                if (isMassEmail)
                {
                    var drafts = toRecipients.Select(recipient => (
                        Recipient: recipient,
                        Html: BuildRenderedHtmlBody(PersonalizeGreeting(selectedEmailType, recipient.fName))))
                        .ToList();

                    foreach (var draft in drafts)
                    {
                        if (launchRequests > 0)
                        {
                            // Outlook can drop back-to-back shell requests while opening a draft.
                            await Task.Delay(TimeSpan.FromSeconds(2));
                        }

                        EmlEmailService.CreateAndOpenEmail([draft.Recipient], [], subject, draft.Html);
                        launchRequests++;
                    }

                    return;
                }

                string htmlBody =
                    BuildRenderedHtmlBody(
                        selectedEmailType);

                EmlEmailService
                    .CreateAndOpenEmail(
                        toRecipients,
                        ccRecipients,
                        subject,
                        htmlBody);
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    (isMassEmail
                        ? $"Requested Outlook to open {launchRequests} of {toRecipients.Count} drafts. Remove recipients whose drafts already opened before retrying.\n\n"
                        : "The Outlook email could not be created.\n\n") +
                    exception.Message,
                    "Outlook Email Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                if (generateButton is not null)
                {
                    generateButton.IsEnabled =
                        true;
                }
            }
        }


        // =========================================================
        // HTML RENDERING
        // =========================================================


        private string BuildRenderedHtmlBody(EmailType emailType)
        {
            if (emailType.displayName == CustomEmailDraftService.TemplateName &&
                EmailThemeComboBox.SelectedItem is EmailThemeService.ThemeOption theme)
            {
                emailType = emailType with { templateFileName = theme.TemplateFileName };
            }

            return EmailContentService.BuildHtmlBody(emailType);
        }



        // =========================================================
        // EMAIL DATA / VALIDATION
        // =========================================================

        private bool TryGetEmailData(
            string actionDescription,
            out EmailType emailType,
            out List<Staff> toRecipients,
            out List<Staff> ccRecipients)
        {
            toRecipients =
                new List<Staff>();

            ccRecipients =
                new List<Staff>();

            if (EmailTypeComboBox.SelectedItem
                is not EmailType selectedEmailType)
            {
                MessageBox.Show(
                    "Please select an email type before continuing.",
                    "No Email Type Selected",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                EmailTypeComboBox.Focus();

                EmailTypeComboBox.IsDropDownOpen =
                    true;

                emailType =
                    null!;

                return false;
            }

            if (IsMassEmail)
            {
                emailType = selectedEmailType;
                MassRecipientGrid.CommitEdit(DataGridEditingUnit.Cell, true);
                MassRecipientGrid.CommitEdit(DataGridEditingUnit.Row, true);
                if (MassRecipients.Count == 0)
                {
                    MessageBox.Show("Add at least one recipient.", "Mass Email",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }

                var addresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int index = 0; index < MassRecipients.Count; index++)
                {
                    var recipient = MassRecipients[index];
                    string address = recipient.Email.Trim();
                    string firstName = recipient.FirstName.Trim();
                    if (firstName.Length == 0 || firstName.Any(char.IsControl) ||
                        !MailAddress.TryCreate(address, out var parsed) || parsed.Address != address ||
                        !addresses.Add(address))
                    {
                        MessageBox.Show($"Row {index + 1} needs a first name and a valid, unique email address.",
                            "Mass Email", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return false;
                    }

                    toRecipients.Add(new Staff(-1 - index, firstName, "", "",
                        Models.Enums.Positions.Unknown, address, false, null, null));
                }

                return true;
            }

            toRecipients =
                RecipientSelections
                    .Where(recipient =>
                        recipient.IsTo)
                    .Select(recipient =>
                        recipient.Staff)
                    .ToList();

            ccRecipients =
                RecipientSelections
                    .Where(recipient =>
                        recipient.IsCc)
                    .Select(recipient =>
                        recipient.Staff)
                    .ToList();

            if (toRecipients.Count == 0)
            {
                MessageBox.Show(
                    $"Please select at least one To recipient before " +
                    $"{actionDescription} the email.",
                    "No To Recipients Selected",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                StaffListBox.Focus();

                emailType =
                    null!;

                return false;
            }

            emailType =
                selectedEmailType;

            return true;
        }


        // =========================================================
        // STAFF
        // =========================================================

        private static List<Staff>
            LoadStaffSafely()
        {
            try
            {
                return EmailStaffService
                    .LoadStaff();
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    "The staff list could not be loaded.\n\n" +
                    exception.Message,
                    "Staff Loading Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return new List<Staff>();
            }
        }
    }


    // =============================================================
    // RECIPIENT SELECTION MODEL
    // =============================================================

    public sealed class EmailRecipientSelection :
        INotifyPropertyChanged
    {
        private bool isTo;
        private bool isCc;
        private string availableTimes = "";


        // =========================================================
        // STAFF
        // =========================================================

        public Staff Staff
        {
            get;
        }

        public string AvailableTimes
        {
            get => availableTimes;
            internal set
            {
                if (availableTimes == value)
                {
                    return;
                }

                availableTimes = value;
                OnPropertyChanged();
            }
        }


        // =========================================================
        // TO
        // =========================================================

        public bool IsTo
        {
            get =>
                isTo;

            set
            {
                if (isTo == value)
                {
                    return;
                }

                isTo =
                    value;

                OnPropertyChanged();

                if (value &&
                    isCc)
                {
                    isCc =
                        false;

                    OnPropertyChanged(
                        nameof(IsCc));
                }
            }
        }


        // =========================================================
        // CC
        // =========================================================

        public bool IsCc
        {
            get =>
                isCc;

            set
            {
                if (isCc == value)
                {
                    return;
                }

                isCc =
                    value;

                OnPropertyChanged();

                if (value &&
                    isTo)
                {
                    isTo =
                        false;

                    OnPropertyChanged(
                        nameof(IsTo));
                }
            }
        }


        // =========================================================
        // CONSTRUCTOR
        // =========================================================

        public EmailRecipientSelection(
            Staff staff)
        {
            ArgumentNullException.ThrowIfNull(
                staff);

            Staff =
                staff;
        }


        // =========================================================
        // CLEAR
        // =========================================================

        public void Clear()
        {
            IsTo =
                false;

            IsCc =
                false;
        }


        // =========================================================
        // PROPERTY CHANGED
        // =========================================================

        public event PropertyChangedEventHandler?
            PropertyChanged;


        private void OnPropertyChanged(
            [CallerMemberName]
            string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(
                    propertyName));
        }
    }
}
