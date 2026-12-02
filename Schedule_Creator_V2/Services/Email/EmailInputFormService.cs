using Microsoft.Win32;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Constants;
using Schedule_Creator_V2.Models.Interfaces;
using Schedule_Creator_V2.Models.Records;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Linq;

namespace Schedule_Creator_V2.Services.Email
{
    public static class EmailInputFormService
    {
        private const string RichTextPrefix =
            "[[RICH_TEXT_HTML]]";

        /*
         * Stores the original configured header/footer image
         * for each input object.
         *
         * This is important because some email types use a
         * specialized header instead of the generic default.
         *
         * If the form is rebuilt after the user has selected
         * a custom image, the original default is still
         * remembered.
         */
        private static readonly ConditionalWeakTable<
            object,
            Dictionary<string, ImagePickerState>>
            ImagePickerStates = new();

        private static readonly HashSet<string>
            RichTextPropertyNames =
                new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase)
                {
                    "EmailBody",
                    "RequestBody",
                    "AnnouncementsIntro",
                    "AttachmentsIntro",
                    "HeaderSubtitle",
                    "SignatureClosing"
                };

        internal static void RegisterPrefilledImage(IEmailInputs input, string propertyName, string source, string defaultValue)
        {
            ImagePickerStates.GetOrCreateValue(input)[propertyName] = new ImagePickerState(defaultValue, source);
        }

        internal static void RegisterGeneratedScheduleImage(CustomImageInputs input, string scheduleName)
        {
            ImagePickerStates.GetOrCreateValue(input)[nameof(CustomImageInputs.ImageSource)] =
                new ImagePickerState(string.Empty, $"Generated schedule image: {scheduleName}") { EmbeddedValue = input.ImageSource };
        }


        // =========================================================
        // FORM BUILDING
        // =========================================================

        public static void BuildEmailInputControls(
            StackPanel container,
            EmailType emailType,
            IEnumerable<Staff>? staffRoster = null)
        {
            container.Children.Clear();

            if (emailType.inputs == null ||
                emailType.inputs.Count == 0)
            {
                ShowNoInputsConfiguredMessage(
                    container);

                return;
            }

            foreach (IEmailInputs inputGroup
                     in emailType.inputs)
            {
                Border inputGroupControl =
                    CreateInputGroup(
                        inputGroup, staffRoster);

                container.Children.Add(
                    inputGroupControl);
            }
        }


        // =========================================================
        // APPLY VALUES
        // =========================================================

        public static void ApplyInputValues(
            StackPanel container)
        {
            foreach (Border border in
                     container.Children
                         .OfType<Border>())
            {
                if (border.Child
                    is not Panel groupPanel)
                {
                    continue;
                }

                foreach (FrameworkElement element in
                         EnumerateInputElements(
                             groupPanel))
                {
                    /*
                     * Image fields use their own control info
                     * because header/footer default handling is
                     * different from a normal TextBox.
                     */
                    if (element is TextBox imageTextBox &&
                        element.Tag is
                            EmailImageControlInfo
                            imageControlInfo)
                    {
                        ApplyImageTextValue(
                            imageTextBox.Text,
                            imageControlInfo);

                        continue;
                    }

                    if (element.Tag is not
                        EmailInputControlInfo
                        controlInfo)
                    {
                        continue;
                    }

                    if (element is TextBox textBox)
                    {
                        SetPropertyValue(
                            controlInfo,
                            textBox.Text);

                        continue;
                    }

                    if (element is
                        RichTextBox richTextBox)
                    {
                        string richTextValue =
                            GetRichTextValue(
                                richTextBox);

                        SetPropertyValue(
                            controlInfo,
                            richTextValue);
                    }
                }
            }
        }


        // =========================================================
        // PLACEHOLDERS
        // =========================================================

        public static void
            ShowNoEmailTypeSelectedMessage(
                StackPanel container)
        {
            ShowPlaceholderMessage(
                container,
                heading:
                    "No Email Type Selected",
                message:
                    "Select an email type to display its input fields.");
        }

        private static void
            ShowNoInputsConfiguredMessage(
                StackPanel container)
        {
            ShowPlaceholderMessage(
                container,
                heading:
                    "No Inputs Configured",
                message:
                    "This email type does not contain any input sections.");
        }


        // =========================================================
        // INPUT GROUP
        // =========================================================

        private static Border CreateInputGroup(
            IEmailInputs inputGroup,
            IEnumerable<Staff>? staffRoster)
        {
            StackPanel groupPanel =
                new StackPanel();

            TextBlock groupHeading =
                new TextBlock
                {
                    Text =
                        inputGroup
                            .GetEmailTypeName(),

                    FontSize = 17,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        CreateBrush(
                            31,
                            41,
                            55),

                    Margin =
                        new Thickness(
                            0,
                            0,
                            0,
                            12)
                };

            groupPanel.Children.Add(
                groupHeading);

            if (inputGroup is TowerBallScoreInputs scores)
            {
                AddTowerBallScoreSelectors(groupPanel, scores, staffRoster ?? Enumerable.Empty<Staff>());
            }
            else if (inputGroup is InterviewJobSelectionInputs interviewJobs)
            {
                AddInterviewJobSelectors(groupPanel, interviewJobs);
            }
            else
            {
            PropertyInfo[] properties =
                inputGroup
                    .GetType()
                    .GetProperties(
                        BindingFlags.Public |
                        BindingFlags.Instance);

            foreach (PropertyInfo property
                     in properties)
            {
                if (property.PropertyType ==
                    typeof(string))
                {
                    AddStringInput(
                        groupPanel,
                        inputGroup,
                        property);
                }
                else if (
                    property.PropertyType ==
                    typeof(List<string>))
                {
                    AddStringListInput(
                        groupPanel,
                        inputGroup,
                        property);
                }
            }

            }

            return new Border
            {
                Margin =
                    new Thickness(
                        0,
                        0,
                        0,
                        16),

                Padding =
                    new Thickness(16),

                Background =
                    Brushes.White,

                BorderBrush =
                    CreateBrush(
                        209,
                        213,
                        219),

                BorderThickness =
                    new Thickness(1),

                CornerRadius =
                    new CornerRadius(6),

                Child =
                    groupPanel
            };
        }


        // =========================================================
        // INTERVIEW JOB SELECTION
        // =========================================================

        private static void AddTowerBallScoreSelectors(
            Panel parent, TowerBallScoreInputs inputs, IEnumerable<Staff> staffRoster)
        {
            var staffList = staffRoster.GroupBy(staff => staff.id)
                .Select(group => group.First())
                .OrderBy(staff => staff.displayName).ToList();

            parent.Children.Add(new TextBlock
            {
                Text = "Add players, enter scores, and drag the grip to reorder the scoreboard.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var picker = new ComboBox
            {
                DisplayMemberPath = nameof(Staff.displayName),
                MinHeight = 36,
                Margin = new Thickness(0, 0, 0, 12),
                ToolTip = "Select a staff member to add as a player"
            };
            var pickerLabel = new TextBlock
            {
                Text = "Add Player",
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            };
            var emptyMessage = new TextBlock
            {
                Text = "No players added yet.",
                Foreground = CreateBrush(107, 114, 128),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var rows = new StackPanel();
            parent.Children.Add(pickerLabel);
            parent.Children.Add(picker);
            parent.Children.Add(emptyMessage);
            parent.Children.Add(rows);

            bool refreshing = false;

            void RefreshPicker()
            {
                refreshing = true;
                try
                {
                    var available = staffList.Where(staff =>
                        !inputs.Entries.TryGetValue(staff.id, out var entry) ||
                        !entry.Included).ToList();
                    picker.SelectedIndex = -1;
                    picker.ItemsSource = available;
                    picker.IsEnabled = available.Count > 0;
                    pickerLabel.Text = staffList.Count == 0
                        ? "Add Player — no staff available"
                        : available.Count == 0
                            ? "Add Player — all staff added"
                            : "Add Player (select staff)";
                    emptyMessage.Visibility = rows.Children.Count == 0
                        ? Visibility.Visible : Visibility.Collapsed;
                }
                finally
                {
                    refreshing = false;
                }
            }

            const string dragFormat = "SCV2.TowerBall.PlayerRow";
            Grid? draggingRow = null;

            void SavePlayerOrder()
            {
                for (int index = 0; index < rows.Children.Count; index++)
                {
                    if (rows.Children[index] is Grid playerRow && playerRow.Tag is int id &&
                        inputs.Entries.TryGetValue(id, out var player))
                        player.DisplayOrder = index;
                }
            }

            void AddPlayerRow(int staffId, TowerBallScoreEntry entry)
            {
                var row = new Grid
                {
                    Margin = new Thickness(0, 0, 0, 8),
                    Tag = staffId,
                    AllowDrop = true,
                    Background = Brushes.Transparent
                };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var grip = new Border
                {
                    Background = CreateBrush(243, 244, 246),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = Cursors.SizeAll,
                    ToolTip = "Drag to reorder this player",
                    Child = new TextBlock
                    {
                        Text = "≡",
                        FontSize = 20,
                        Foreground = CreateBrush(107, 114, 128)
                    }
                };

                Point? dragStart = null;
                grip.PreviewMouseLeftButtonDown += (_, e) =>
                    dragStart = e.GetPosition(grip);
                grip.PreviewMouseLeftButtonUp += (_, _) => dragStart = null;
                grip.MouseMove += (_, e) =>
                {
                    if (e.LeftButton != MouseButtonState.Pressed || dragStart is not Point start)
                    {
                        dragStart = null;
                        return;
                    }
                    Point current = e.GetPosition(grip);
                    if (Math.Abs(current.X - start.X) < SystemParameters.MinimumHorizontalDragDistance &&
                        Math.Abs(current.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
                        return;

                    dragStart = null;
                    draggingRow = row;
                    try
                    {
                        DragDrop.DoDragDrop(grip, new DataObject(dragFormat, staffId), DragDropEffects.Move);
                    }
                    finally
                    {
                        draggingRow = null;
                        foreach (Grid playerRow in rows.Children.OfType<Grid>())
                            playerRow.Background = Brushes.Transparent;
                    }
                };

                row.PreviewDragOver += (_, e) =>
                {
                    if (draggingRow is null || draggingRow == row || !e.Data.GetDataPresent(dragFormat))
                    {
                        e.Effects = DragDropEffects.None;
                    }
                    else
                    {
                        e.Effects = DragDropEffects.Move;
                        row.Background = CreateBrush(220, 235, 226);
                    }
                    e.Handled = true;
                };
                row.PreviewDragLeave += (_, _) => row.Background = Brushes.Transparent;
                row.PreviewDrop += (_, e) =>
                {
                    row.Background = Brushes.Transparent;
                    e.Handled = true;
                    if (draggingRow is not Grid source || source == row ||
                        !e.Data.GetDataPresent(dragFormat))
                        return;

                    int from = rows.Children.IndexOf(source);
                    int target = rows.Children.IndexOf(row);
                    if (from < 0 || target < 0)
                        return;

                    bool after = e.GetPosition(row).Y >= row.ActualHeight / 2;
                    int destination = target + (after ? 1 : 0);
                    if (from < destination) destination--;
                    rows.Children.RemoveAt(from);
                    rows.Children.Insert(destination, source);
                    SavePlayerOrder();
                    e.Effects = DragDropEffects.Move;
                };

                var name = new TextBlock
                {
                    Text = entry.Name,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };
                var score = new TextBox
                {
                    Text = entry.Score,
                    MinHeight = 36,
                    Margin = new Thickness(8, 0, 8, 0),
                    Padding = new Thickness(6),
                    TextWrapping = TextWrapping.Wrap,
                    ToolTip = "Score (any text)"
                };
                EmailValidationService.SetIsRequired(score, true);
                score.TextChanged += (_, _) => entry.Score = score.Text;

                var remove = new Button
                {
                    Content = "Delete",
                    Padding = new Thickness(10, 4, 10, 4),
                    VerticalAlignment = VerticalAlignment.Center,
                    ToolTip = "Remove player from this scoreboard"
                };
                remove.Click += (_, _) =>
                {
                    inputs.Entries.Remove(staffId);
                    rows.Children.Remove(row);
                    SavePlayerOrder();
                    RefreshPicker();
                };

                Grid.SetColumn(name, 1);
                Grid.SetColumn(score, 2);
                Grid.SetColumn(remove, 3);
                row.Children.Add(grip);
                row.Children.Add(name);
                row.Children.Add(score);
                row.Children.Add(remove);
                rows.Children.Add(row);
            }

            foreach (var pair in inputs.Entries.Where(pair => pair.Value.Included)
                         .OrderBy(pair => pair.Value.DisplayOrder))
                AddPlayerRow(pair.Key, pair.Value);
            SavePlayerOrder();

            picker.SelectionChanged += (_, _) =>
            {
                if (refreshing || picker.SelectedItem is not Staff staff)
                    return;

                if (inputs.Entries.TryGetValue(staff.id, out var existing) && existing.Included)
                    return;

                var entry = new TowerBallScoreEntry(staff.displayName) { Included = true };
                inputs.Entries[staff.id] = entry;
                AddPlayerRow(staff.id, entry);
                SavePlayerOrder();
                RefreshPicker();
            };

            RefreshPicker();
        }

        private static void AddInterviewJobSelectors(
            Panel parent,
            InterviewJobSelectionInputs inputs)
        {
            parent.Children.Add(new TextBlock
            {
                Text = "Select one or more positions to include in this email:",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10),
                Foreground = CreateBrush(55, 65, 81)
            });

            foreach (InterviewJobDefinition job in InterviewJobCatalog.Jobs)
            {
                CheckBox option = new CheckBox
                {
                    Content = job.Title,
                    IsChecked = inputs.SelectedJobs.Contains(job.Title),
                    Margin = new Thickness(0, 0, 0, 10),
                    FontSize = 14
                };

                option.Checked += (_, _) =>
                {
                    if (!inputs.SelectedJobs.Contains(job.Title))
                        inputs.SelectedJobs.Add(job.Title);
                };

                option.Unchecked += (_, _) =>
                {
                    if (inputs.SelectedJobs.Count <= 1 &&
                        inputs.SelectedJobs.Contains(job.Title))
                    {
                        // An email using the position selector must include at least one position.
                        option.IsChecked = true;
                        return;
                    }

                    inputs.SelectedJobs.RemoveAll(
                        title => string.Equals(
                            title, job.Title, StringComparison.OrdinalIgnoreCase));
                };

                parent.Children.Add(option);
            }
        }


        // =========================================================
        // STRING INPUT
        // =========================================================

        private static void AddStringInput(
            Panel parent,
            IEmailInputs inputGroup,
            PropertyInfo property)
        {
            /*
             * These three properties receive the custom image
             * picker instead of a regular TextBox.
             */
            if (IsImageSourceProperty(
                    property.Name))
            {
                AddImageSourceInput(
                    parent,
                    inputGroup,
                    property);

                return;
            }

            if (ShouldUseRichTextEditor(
                    property.Name))
            {
                AddRichTextInput(
                    parent,
                    inputGroup,
                    property);

                return;
            }

            bool isMultiline =
                ShouldUseMultilineTextBox(
                    property.Name);

            TextBlock label =
                CreateLabel(
                    property.Name);

            string currentValue =
                property
                    .GetValue(inputGroup)?
                    .ToString()
                ?? string.Empty;

            TextBox textBox =
                new TextBox
                {
                    Text =
                        currentValue,

                    MinHeight =
                        isMultiline
                            ? 100
                            : 36,

                    Margin =
                        new Thickness(
                            0,
                            0,
                            0,
                            14),

                    Padding =
                        new Thickness(8),

                    AcceptsReturn =
                        isMultiline,

                    TextWrapping =
                        isMultiline
                            ? TextWrapping.Wrap
                            : TextWrapping.NoWrap,

                    VerticalContentAlignment =
                        isMultiline
                            ? VerticalAlignment.Top
                            : VerticalAlignment.Center,

                    VerticalScrollBarVisibility =
                        isMultiline
                            ? ScrollBarVisibility.Auto
                            : ScrollBarVisibility.Disabled,

                    Tag =
                        new EmailInputControlInfo(
                            inputGroup,
                            property)
                };

            parent.Children.Add(
                label);

            parent.Children.Add(
                textBox);
        }


        // =========================================================
        // IMAGE INPUT
        // =========================================================

        private static void AddImageSourceInput(
            Panel parent,
            IEmailInputs inputGroup,
            PropertyInfo property)
        {
            bool hasDefaultImage =
                IsDefaultImageProperty(
                    property.Name);

            ImagePickerState state =
                GetImagePickerState(
                    inputGroup,
                    property);

            string currentValue =
                property
                    .GetValue(inputGroup)?
                    .ToString()
                ?? string.Empty;

            bool usingDefault =
                hasDefaultImage &&
                string.Equals(
                    currentValue,
                    state.DefaultValue,
                    StringComparison.Ordinal);

            TextBlock label =
                CreateLabel(
                    property.Name);

            TextBlock instructions =
                new TextBlock
                {
                    Text =
                        GetImageInstructions(
                            property.Name),

                    FontSize = 12,

                    Foreground =
                        CreateBrush(
                            107,
                            114,
                            128),

                    Margin =
                        new Thickness(
                            0,
                            0,
                            0,
                            6),

                    TextWrapping =
                        TextWrapping.Wrap
                };

            /*
             * Do not display a giant Base64 default image
             * inside the TextBox.
             */
            string displayedValue =
                usingDefault
                    ? string.Empty
                    : state.DisplayValue;

            TextBox imageSourceTextBox =
                new TextBox
                {
                    Text =
                        displayedValue,

                    Height = 38,

                    Padding =
                        new Thickness(
                            10,
                            5,
                            10,
                            5),

                    VerticalContentAlignment =
                        VerticalAlignment.Center,

                    HorizontalScrollBarVisibility =
                        ScrollBarVisibility.Auto,

                    TextWrapping =
                        TextWrapping.NoWrap
                };

            /*
 * HeaderImageUrl has a configured default image,
 * so the user does not need to provide a value.
 */
            bool requiresUserImage =
                !property.Name.Equals(
                    nameof(
                        CustomHeaderInputs
                            .HeaderImageUrl),
                    StringComparison.OrdinalIgnoreCase);

            EmailValidationService.SetIsRequired(
                imageSourceTextBox,
                requiresUserImage);

            Button browseButton =
                new Button
                {
                    Content =
                        "Browse...",

                    MinWidth = 100,

                    Height = 38,

                    Margin =
                        new Thickness(
                            8,
                            0,
                            0,
                            0),

                    Padding =
                        new Thickness(
                            14,
                            5,
                            14,
                            5),

                    Background =
                        CreateBrush(
                            0,
                            102,
                            51),

                    Foreground =
                        Brushes.White,

                    BorderBrush =
                        CreateBrush(
                            0,
                            102,
                            51),

                    FontWeight =
                        FontWeights.SemiBold,

                    Cursor =
                        Cursors.Hand
                };

            Button? useDefaultButton =
                null;

            if (hasDefaultImage)
            {
                useDefaultButton =
                    new Button
                    {
                        Content =
                            "Use Default",

                        MinWidth = 100,

                        Height = 38,

                        Margin =
                            new Thickness(
                                8,
                                0,
                                0,
                                0),

                        Padding =
                            new Thickness(
                                12,
                                5,
                                12,
                                5),

                        Background =
                            CreateBrush(
                                249,
                                250,
                                251),

                        Foreground =
                            CreateBrush(
                                55,
                                65,
                                81),

                        BorderBrush =
                            CreateBrush(
                                209,
                                213,
                                219),

                        Cursor =
                            Cursors.Hand,

                        IsEnabled =
                            !usingDefault
                    };
            }

            TextBlock statusText =
                new TextBlock
                {
                    FontSize = 12,

                    Foreground =
                        CreateBrush(
                            93,
                            116,
                            107),

                    Margin =
                        new Thickness(
                            0,
                            6,
                            0,
                            14),

                    TextWrapping =
                        TextWrapping.Wrap
                };


            // -----------------------------------------------------
            // GRID
            // -----------------------------------------------------

            Grid inputGrid =
                new Grid();

            inputGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        new GridLength(
                            1,
                            GridUnitType.Star)
                });

            inputGrid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        GridLength.Auto
                });

            if (hasDefaultImage)
            {
                inputGrid.ColumnDefinitions.Add(
                    new ColumnDefinition
                    {
                        Width =
                            GridLength.Auto
                    });
            }

            Grid.SetColumn(
                imageSourceTextBox,
                0);

            Grid.SetColumn(
                browseButton,
                1);

            inputGrid.Children.Add(
                imageSourceTextBox);

            inputGrid.Children.Add(
                browseButton);

            if (useDefaultButton
                is not null)
            {
                Grid.SetColumn(
                    useDefaultButton,
                    2);

                inputGrid.Children.Add(
                    useDefaultButton);
            }


            // -----------------------------------------------------
            // IMAGE CONTROL INFO
            // -----------------------------------------------------

            EmailImageControlInfo
                imageControlInfo =
                    new EmailImageControlInfo(
                        inputGroup,
                        property,
                        state,
                        hasDefaultImage);

            imageSourceTextBox.Tag =
                imageControlInfo;


            // -----------------------------------------------------
            // INITIAL STATUS
            // -----------------------------------------------------

            UpdateImagePickerStatus(
                statusText,
                useDefaultButton,
                property.Name,
                currentValue,
                state,
                hasDefaultImage);


            // -----------------------------------------------------
            // MANUAL TEXT ENTRY
            // -----------------------------------------------------

            imageSourceTextBox.TextChanged +=
                (_, _) =>
                {
                    /*
                     * If header/footer text is cleared,
                     * immediately return to the configured
                     * default.
                     */
                    string text =
                        imageSourceTextBox
                            .Text
                            .Trim();

                    state.EmbeddedValue = null;
                    state.DisplayValue =
                        text;

                    if (hasDefaultImage &&
                        string.IsNullOrWhiteSpace(
                            text))
                    {
                        property.SetValue(
                            inputGroup,
                            state.DefaultValue);

                        UpdateImagePickerStatus(
                            statusText,
                            useDefaultButton,
                            property.Name,
                            state.DefaultValue,
                            state,
                            hasDefaultImage);

                        return;
                    }

                    /*
                     * Content images may be completely empty.
                     */
                    if (!hasDefaultImage &&
                        string.IsNullOrWhiteSpace(
                            text))
                    {
                        property.SetValue(
                            inputGroup,
                            string.Empty);

                        UpdateImagePickerStatus(
                            statusText,
                            useDefaultButton,
                            property.Name,
                            string.Empty,
                            state,
                            hasDefaultImage);

                        return;
                    }

                    /*
                     * URLs and manually pasted Base64 can be
                     * written directly to the model.
                     *
                     * Local paths are converted when the form
                     * values are applied or focus leaves the
                     * field.
                     */
                    property.SetValue(
                        inputGroup,
                        text);

                    UpdateImagePickerStatus(
                        statusText,
                        useDefaultButton,
                        property.Name,
                        text,
                        state,
                        hasDefaultImage);
                };


            // -----------------------------------------------------
            // LOCAL PATH ENTERED MANUALLY
            // -----------------------------------------------------

            imageSourceTextBox.LostFocus +=
                (_, _) =>
                {
                    try
                    {
                        ApplyImageTextValue(
                            imageSourceTextBox.Text,
                            imageControlInfo);

                        string resolvedValue =
                            property
                                .GetValue(inputGroup)?
                                .ToString()
                            ?? string.Empty;

                        UpdateImagePickerStatus(
                            statusText,
                            useDefaultButton,
                            property.Name,
                            resolvedValue,
                            state,
                            hasDefaultImage);
                    }
                    catch (Exception exception)
                    {
                        statusText.Text =
                            exception.Message;

                        statusText.Foreground =
                            CreateBrush(
                                185,
                                28,
                                28);
                    }
                };


            // -----------------------------------------------------
            // BROWSE
            // -----------------------------------------------------

            browseButton.Click +=
                (_, _) =>
                {
                    OpenFileDialog dialog =
                        new OpenFileDialog
                        {
                            Title =
                                GetImageDialogTitle(
                                    property.Name),

                            Filter =
                                "Image Files|" +
                                "*.jpg;*.jpeg;*.png;*.gif;*.bmp|" +
                                "JPEG Images|*.jpg;*.jpeg|" +
                                "PNG Images|*.png|" +
                                "GIF Images|*.gif|" +
                                "Bitmap Images|*.bmp",

                            CheckFileExists =
                                true,

                            Multiselect =
                                false
                        };

                    /*
                     * Reopen the picker in the directory of
                     * the most recently selected local image.
                     */
                    if (File.Exists(
                            state.DisplayValue))
                    {
                        string? directory =
                            Path.GetDirectoryName(
                                state.DisplayValue);

                        if (!string.IsNullOrWhiteSpace(
                                directory))
                        {
                            dialog.InitialDirectory =
                                directory;
                        }
                    }

                    if (dialog.ShowDialog() !=
                        true)
                    {
                        return;
                    }

                    try
                    {
                        string dataUri =
                            ConvertImageFileToDataUri(
                                dialog.FileName);

                        /*
                         * Store the Base64 data URI internally
                         * so all current email renderers can use
                         * the image without needing a raw local
                         * Windows path.
                         */
                        property.SetValue(
                            inputGroup,
                            dataUri);

                        state.DisplayValue =
                            dialog.FileName;

                        imageSourceTextBox.Text =
                            dialog.FileName;

                        UpdateImagePickerStatus(
                            statusText,
                            useDefaultButton,
                            property.Name,
                            dataUri,
                            state,
                            hasDefaultImage);
                    }
                    catch (Exception exception)
                    {
                        MessageBox.Show(
                            exception.Message,
                            "Image Selection Error",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                };


            // -----------------------------------------------------
            // USE DEFAULT
            // -----------------------------------------------------

            if (useDefaultButton
                is not null)
            {
                useDefaultButton.Click +=
                    (_, _) =>
                    {
                        property.SetValue(
                            inputGroup,
                            state.DefaultValue);

                        state.DisplayValue =
                            string.Empty;

                        imageSourceTextBox.Text =
                            string.Empty;

                        UpdateImagePickerStatus(
                            statusText,
                            useDefaultButton,
                            property.Name,
                            state.DefaultValue,
                            state,
                            hasDefaultImage);
                    };
            }


            // -----------------------------------------------------
            // APPLY PAGE-LEVEL XAML STYLES WHEN AVAILABLE
            // -----------------------------------------------------

            ApplyNamedStyleWhenLoaded(
                imageSourceTextBox,
                "EmailImagePathTextBoxStyle");

            ApplyNamedStyleWhenLoaded(
                browseButton,
                "EmailImageBrowseButtonStyle");

            ApplyNamedStyleWhenLoaded(
                statusText,
                "EmailImageStatusTextStyle");


            // -----------------------------------------------------
            // ADD CONTROLS
            // -----------------------------------------------------

            parent.Children.Add(
                label);

            parent.Children.Add(
                instructions);

            parent.Children.Add(
                inputGrid);

            parent.Children.Add(
                statusText);
        }


        // =========================================================
        // IMAGE HELPERS
        // =========================================================

        private static bool IsImageSourceProperty(
            string propertyName)
        {
            return propertyName.Equals(
                       nameof(
                           CustomImageInputs
                               .ImageSource),
                       StringComparison.OrdinalIgnoreCase) ||

                   propertyName.Equals(
                       nameof(
                           CustomHeaderInputs
                               .HeaderImageUrl),
                       StringComparison.OrdinalIgnoreCase) ||

                   propertyName.Equals(
                       nameof(
                           CustomFooterInputs
                               .FooterLogoSource),
                       StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsDefaultImageProperty(
            string propertyName)
        {
            return propertyName.Equals(
                       nameof(
                           CustomHeaderInputs
                               .HeaderImageUrl),
                       StringComparison.OrdinalIgnoreCase) ||

                   propertyName.Equals(
                       nameof(
                           CustomFooterInputs
                               .FooterLogoSource),
                       StringComparison.OrdinalIgnoreCase);
        }

        private static ImagePickerState
            GetImagePickerState(
                IEmailInputs inputGroup,
                PropertyInfo property)
        {
            Dictionary<string, ImagePickerState>
                states =
                    ImagePickerStates
                        .GetOrCreateValue(
                            inputGroup);

            if (states.TryGetValue(
                    property.Name,
                    out ImagePickerState? state))
            {
                return state;
            }

            string currentValue =
                property
                    .GetValue(inputGroup)?
                    .ToString()
                ?? string.Empty;

            string defaultValue =
                string.Empty;

            if (property.Name.Equals(
                    nameof(
                        CustomHeaderInputs
                            .HeaderImageUrl),
                    StringComparison.OrdinalIgnoreCase))
            {
                /*
                 * Preserve the header already assigned to this
                 * specific email type.
                 *
                 * Examples:
                 * - default header
                 * - upcoming class header
                 * - welcome-to-team header
                 */
                defaultValue =
                    string.IsNullOrWhiteSpace(
                        currentValue)
                        ? EmailImageSources
                            .Default_HeaderImage
                        : currentValue;
            }
            else if (property.Name.Equals(
                         nameof(
                             CustomFooterInputs
                                 .FooterLogoSource),
                         StringComparison.OrdinalIgnoreCase))
            {
                defaultValue =
                    string.IsNullOrWhiteSpace(
                        currentValue)
                        ? EmailImageSources
                            .Default_FooterImage
                        : currentValue;
            }

            if (IsDefaultImageProperty(
                    property.Name) &&
                string.IsNullOrWhiteSpace(
                    currentValue))
            {
                property.SetValue(
                    inputGroup,
                    defaultValue);

                currentValue =
                    defaultValue;
            }

            string displayValue =
                IsDefaultImageProperty(
                    property.Name)
                    ? string.Empty
                    : GetSafeImageDisplayValue(
                        currentValue);

            state =
                new ImagePickerState(
                    defaultValue,
                    displayValue);

            states[property.Name] =
                state;

            return state;
        }

        private static void ApplyImageTextValue(
            string text,
            EmailImageControlInfo controlInfo)
        {
            string trimmedValue =
                text?.Trim()
                ?? string.Empty;

            if (controlInfo.State.EmbeddedValue is { } image
                && string.Equals(trimmedValue, controlInfo.State.DisplayValue, StringComparison.Ordinal))
            {
                controlInfo.Property.SetValue(controlInfo.InputGroup, image);
                return;
            }

            controlInfo.State.EmbeddedValue = null;

            if (controlInfo.HasDefaultImage &&
                string.IsNullOrWhiteSpace(
                    trimmedValue))
            {
                controlInfo.Property.SetValue(
                    controlInfo.InputGroup,
                    controlInfo.State
                        .DefaultValue);

                controlInfo.State.DisplayValue =
                    string.Empty;

                return;
            }

            if (!controlInfo.HasDefaultImage &&
                string.IsNullOrWhiteSpace(
                    trimmedValue))
            {
                controlInfo.Property.SetValue(
                    controlInfo.InputGroup,
                    string.Empty);

                controlInfo.State.DisplayValue =
                    string.Empty;

                return;
            }

            controlInfo.State.DisplayValue =
                trimmedValue;

            /*
             * If a path was manually entered instead of
             * selected through Browse, convert it here.
             */
            if (File.Exists(
                    trimmedValue))
            {
                string dataUri =
                    ConvertImageFileToDataUri(
                        trimmedValue);

                controlInfo.Property.SetValue(
                    controlInfo.InputGroup,
                    dataUri);

                return;
            }

            /*
             * URL/Base64 values remain unchanged.
             */
            controlInfo.Property.SetValue(
                controlInfo.InputGroup,
                trimmedValue);
        }

        private static string
            ConvertImageFileToDataUri(
                string imageFilePath)
        {
            if (!File.Exists(
                    imageFilePath))
            {
                throw new FileNotFoundException(
                    "The selected image file could not be found.",
                    imageFilePath);
            }

            string mimeType =
                GetImageMimeType(
                    imageFilePath);

            byte[] imageBytes =
                File.ReadAllBytes(
                    imageFilePath);

            string base64 =
                Convert.ToBase64String(
                    imageBytes);

            return
                $"data:{mimeType};base64,{base64}";
        }

        private static string GetImageMimeType(
            string imageFilePath)
        {
            string extension =
                Path.GetExtension(
                        imageFilePath)
                    .ToLowerInvariant();

            return extension switch
            {
                ".jpg" =>
                    "image/jpeg",

                ".jpeg" =>
                    "image/jpeg",

                ".png" =>
                    "image/png",

                ".gif" =>
                    "image/gif",

                ".bmp" =>
                    "image/bmp",

                _ =>
                    throw new
                        InvalidOperationException(
                            "Unsupported image format. " +
                            "Use JPG, JPEG, PNG, GIF, or BMP.")
            };
        }

        private static string GetImageInstructions(
            string propertyName)
        {
            if (propertyName.Equals(
                    nameof(
                        CustomHeaderInputs
                            .HeaderImageUrl),
                    StringComparison.OrdinalIgnoreCase))
            {
                return
                    "The configured header image is used by default. " +
                    "Choose a replacement image from your computer, " +
                    "or paste an image URL/Base64 source.";
            }

            if (propertyName.Equals(
                    nameof(
                        CustomFooterInputs
                            .FooterLogoSource),
                    StringComparison.OrdinalIgnoreCase))
            {
                return
                    "The configured footer logo is used by default. " +
                    "Choose a replacement image from your computer, " +
                    "or paste an image URL/Base64 source.";
            }

            return
                "Choose a JPG, PNG, GIF, or BMP image from your " +
                "computer, or paste an image URL/Base64 source.";
        }

        private static string GetImageDialogTitle(
            string propertyName)
        {
            if (propertyName.Equals(
                    nameof(
                        CustomHeaderInputs
                            .HeaderImageUrl),
                    StringComparison.OrdinalIgnoreCase))
            {
                return
                    "Select Header Image";
            }

            if (propertyName.Equals(
                    nameof(
                        CustomFooterInputs
                            .FooterLogoSource),
                    StringComparison.OrdinalIgnoreCase))
            {
                return
                    "Select Footer Logo";
            }

            return
                "Select Email Image";
        }

        private static void
            UpdateImagePickerStatus(
                TextBlock statusText,
                Button? useDefaultButton,
                string propertyName,
                string currentValue,
                ImagePickerState state,
                bool hasDefaultImage)
        {
            bool usingDefault =
                hasDefaultImage &&
                string.Equals(
                    currentValue,
                    state.DefaultValue,
                    StringComparison.Ordinal);

            if (usingDefault)
            {
                if (propertyName.Equals(
                        nameof(
                            CustomHeaderInputs
                                .HeaderImageUrl),
                        StringComparison.OrdinalIgnoreCase))
                {
                    statusText.Text =
                        "Using the configured default header image.";
                }
                else
                {
                    statusText.Text =
                        "Using the configured default footer logo.";
                }

                statusText.Foreground =
                    CreateBrush(
                        93,
                        116,
                        107);

                if (useDefaultButton
                    is not null)
                {
                    useDefaultButton.IsEnabled =
                        false;
                }

                return;
            }

            if (string.IsNullOrWhiteSpace(
                    currentValue))
            {
                statusText.Text =
                    "No image selected.";

                statusText.Foreground =
                    CreateBrush(
                        107,
                        114,
                        128);

                if (useDefaultButton
                    is not null)
                {
                    useDefaultButton.IsEnabled =
                        true;
                }

                return;
            }

            if (!string.IsNullOrWhiteSpace(
                    state.DisplayValue) &&
                File.Exists(
                    state.DisplayValue))
            {
                statusText.Text =
                    "Selected: " +
                    Path.GetFileName(
                        state.DisplayValue);
            }
            else if (
                currentValue.StartsWith(
                    "data:image/",
                    StringComparison.OrdinalIgnoreCase))
            {
                statusText.Text =
                    "Using a custom embedded image.";
            }
            else if (
                Uri.TryCreate(
                    currentValue,
                    UriKind.Absolute,
                    out Uri? imageUri) &&
                (imageUri.Scheme.Equals(
                     Uri.UriSchemeHttp,
                     StringComparison.OrdinalIgnoreCase) ||
                 imageUri.Scheme.Equals(
                     Uri.UriSchemeHttps,
                     StringComparison.OrdinalIgnoreCase)))
            {
                statusText.Text =
                    "Using a custom image URL.";
            }
            else
            {
                statusText.Text =
                    "Custom image source entered.";
            }

            statusText.Foreground =
                CreateBrush(
                    15,
                    86,
                    64);

            if (useDefaultButton
                is not null)
            {
                useDefaultButton.IsEnabled =
                    true;
            }
        }

        private static string
            GetSafeImageDisplayValue(
                string value)
        {
            if (string.IsNullOrWhiteSpace(
                    value))
            {
                return string.Empty;
            }

            /*
             * Never show giant embedded Base64 strings
             * automatically in the UI.
             */
            if (value.StartsWith(
                    "data:image/",
                    StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            return value;
        }

        private static void
            ApplyNamedStyleWhenLoaded(
                FrameworkElement element,
                string resourceKey)
        {
            element.Loaded +=
                (_, _) =>
                {
                    if (element.TryFindResource(
                            resourceKey)
                        is Style style)
                    {
                        element.Style =
                            style;
                    }
                };
        }


        // =========================================================
        // RICH TEXT
        // =========================================================

        private static void AddRichTextInput(
            Panel parent,
            IEmailInputs inputGroup,
            PropertyInfo property)
        {
            TextBlock label =
                CreateLabel(
                    property.Name);

            TextBlock instructions =
                new TextBlock
                {
                    Text =
                        "Select text and use the formatting toolbar.",

                    FontSize = 12,

                    Foreground =
                        CreateBrush(
                            107,
                            114,
                            128),

                    Margin =
                        new Thickness(
                            0,
                            0,
                            0,
                            5)
                };

            RichTextBox editor =
                new RichTextBox
                {
                    MinHeight = 130,

                    Padding =
                        new Thickness(8),

                    BorderThickness =
                        new Thickness(0),

                    AcceptsReturn =
                        true,

                    VerticalScrollBarVisibility =
                        ScrollBarVisibility.Auto,

                    Background =
                        Brushes.White,

                    Tag =
                        new EmailInputControlInfo(
                            inputGroup,
                            property)
                };

            SpellCheck.SetIsEnabled(
                editor,
                true);

            string currentValue =
                property
                    .GetValue(inputGroup)?
                    .ToString()
                ?? string.Empty;

            LoadRichTextValue(
                editor,
                currentValue);

            StackPanel toolbar =
                new StackPanel
                {
                    Orientation =
                        Orientation.Horizontal
                };

            toolbar.Children.Add(
                CreateFormatButton(
                    CreateBoldButtonContent(),
                    "Bold",
                    EditingCommands.ToggleBold,
                    editor,
                    new Thickness(
                        0,
                        0,
                        4,
                        0)));

            toolbar.Children.Add(
                CreateFormatButton(
                    CreateItalicButtonContent(),
                    "Italic",
                    EditingCommands.ToggleItalic,
                    editor,
                    new Thickness(
                        0,
                        0,
                        4,
                        0)));

            toolbar.Children.Add(
                CreateFormatButton(
                    CreateUnderlineButtonContent(),
                    "Underline",
                    EditingCommands.ToggleUnderline,
                    editor,
                    new Thickness(
                        0,
                        0,
                        12,
                        0)));

            toolbar.Children.Add(
                CreateFormatButton(
                    "• List",
                    "Bulleted List",
                    EditingCommands.ToggleBullets,
                    editor,
                    new Thickness(
                        0,
                        0,
                        4,
                        0),
                    minWidth:
                        58));

            toolbar.Children.Add(
                CreateFormatButton(
                    "1. List",
                    "Numbered List",
                    EditingCommands.ToggleNumbering,
                    editor,
                    new Thickness(0),
                    minWidth:
                        64));

            Border toolbarBorder =
                new Border
                {
                    Padding =
                        new Thickness(6),

                    Background =
                        CreateBrush(
                            249,
                            250,
                            251),

                    BorderBrush =
                        CreateBrush(
                            229,
                            231,
                            235),

                    BorderThickness =
                        new Thickness(
                            0,
                            0,
                            0,
                            1),

                    Child =
                        toolbar
                };

            Grid editorGrid =
                new Grid();

            editorGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height =
                        GridLength.Auto
                });

            editorGrid.RowDefinitions.Add(
                new RowDefinition
                {
                    Height =
                        new GridLength(
                            1,
                            GridUnitType.Star)
                });

            Grid.SetRow(
                toolbarBorder,
                0);

            Grid.SetRow(
                editor,
                1);

            editorGrid.Children.Add(
                toolbarBorder);

            editorGrid.Children.Add(
                editor);

            Border editorBorder =
                new Border
                {
                    Margin =
                        new Thickness(
                            0,
                            0,
                            0,
                            14),

                    BorderBrush =
                        CreateBrush(
                            209,
                            213,
                            219),

                    BorderThickness =
                        new Thickness(1),

                    CornerRadius =
                        new CornerRadius(4),

                    Background =
                        Brushes.White,

                    ClipToBounds =
                        true,

                    Child =
                        editorGrid
                };

            parent.Children.Add(
                label);

            parent.Children.Add(
                instructions);

            parent.Children.Add(
                editorBorder);
        }


        // =========================================================
        // FORMAT BUTTONS
        // =========================================================

        private static Button CreateFormatButton(
            object content,
            string toolTip,
            ICommand command,
            RichTextBox commandTarget,
            Thickness margin,
            double minWidth = 32)
        {
            return new Button
            {
                Content =
                    content,

                ToolTip =
                    toolTip,

                Command =
                    command,

                CommandTarget =
                    commandTarget,

                Focusable =
                    false,

                MinWidth =
                    minWidth,

                Height =
                    28,

                Padding =
                    new Thickness(
                        7,
                        2,
                        7,
                        2),

                Margin =
                    margin,

                VerticalContentAlignment =
                    VerticalAlignment.Center,

                HorizontalContentAlignment =
                    HorizontalAlignment.Center
            };
        }

        private static TextBlock
            CreateBoldButtonContent()
        {
            return new TextBlock
            {
                Text =
                    "B",

                FontWeight =
                    FontWeights.Bold
            };
        }

        private static TextBlock
            CreateItalicButtonContent()
        {
            return new TextBlock
            {
                Text =
                    "I",

                FontStyle =
                    FontStyles.Italic
            };
        }

        private static TextBlock
            CreateUnderlineButtonContent()
        {
            return new TextBlock
            {
                Text =
                    "U",

                TextDecorations =
                    TextDecorations.Underline
            };
        }


        // =========================================================
        // STRING LIST INPUT
        // =========================================================

        private static void AddStringListInput(
            Panel parent,
            IEmailInputs inputGroup,
            PropertyInfo property)
        {
            TextBlock label =
                CreateLabel(
                    property.Name);

            TextBlock instructions =
                new TextBlock
                {
                    Text =
                        "Enter one item per line.",

                    FontSize =
                        12,

                    Foreground =
                        CreateBrush(
                            107,
                            114,
                            128),

                    Margin =
                        new Thickness(
                            0,
                            0,
                            0,
                            5)
                };

            List<string> currentItems =
                property
                    .GetValue(inputGroup)
                    as List<string>
                ?? new List<string>();

            TextBox textBox =
                new TextBox
                {
                    Text =
                        string.Join(
                            Environment.NewLine,
                            currentItems),

                    MinHeight =
                        120,

                    Margin =
                        new Thickness(
                            0,
                            0,
                            0,
                            14),

                    Padding =
                        new Thickness(8),

                    AcceptsReturn =
                        true,

                    TextWrapping =
                        TextWrapping.Wrap,

                    VerticalContentAlignment =
                        VerticalAlignment.Top,

                    VerticalScrollBarVisibility =
                        ScrollBarVisibility.Auto,

                    Tag =
                        new EmailInputControlInfo(
                            inputGroup,
                            property)
                };

            parent.Children.Add(
                label);

            parent.Children.Add(
                instructions);

            parent.Children.Add(
                textBox);
        }


        // =========================================================
        // LABELS
        // =========================================================

        private static TextBlock CreateLabel(
            string propertyName)
        {
            return new TextBlock
            {
                Text =
                    ConvertPropertyNameToLabel(
                        propertyName),

                FontWeight =
                    FontWeights.SemiBold,

                Foreground =
                    CreateBrush(
                        55,
                        65,
                        81),

                Margin =
                    new Thickness(
                        0,
                        0,
                        0,
                        5)
            };
        }


        // =========================================================
        // PLACEHOLDER
        // =========================================================

        private static void
            ShowPlaceholderMessage(
                StackPanel container,
                string heading,
                string message)
        {
            container.Children.Clear();

            StackPanel messagePanel =
                new StackPanel
                {
                    HorizontalAlignment =
                        HorizontalAlignment.Center
                };

            TextBlock headingText =
                new TextBlock
                {
                    Text =
                        heading,

                    FontSize =
                        18,

                    FontWeight =
                        FontWeights.SemiBold,

                    Foreground =
                        CreateBrush(
                            75,
                            85,
                            99),

                    HorizontalAlignment =
                        HorizontalAlignment.Center
                };

            TextBlock messageText =
                new TextBlock
                {
                    Text =
                        message,

                    Margin =
                        new Thickness(
                            0,
                            8,
                            0,
                            0),

                    TextAlignment =
                        TextAlignment.Center,

                    TextWrapping =
                        TextWrapping.Wrap,

                    Foreground =
                        CreateBrush(
                            107,
                            114,
                            128),

                    HorizontalAlignment =
                        HorizontalAlignment.Center
                };

            messagePanel.Children.Add(
                headingText);

            messagePanel.Children.Add(
                messageText);

            Border placeholder =
                new Border
                {
                    Padding =
                        new Thickness(30),

                    HorizontalAlignment =
                        HorizontalAlignment.Stretch,

                    Background =
                        Brushes.White,

                    BorderBrush =
                        CreateBrush(
                            209,
                            213,
                            219),

                    BorderThickness =
                        new Thickness(1),

                    CornerRadius =
                        new CornerRadius(6),

                    Child =
                        messagePanel
                };

            container.Children.Add(
                placeholder);
        }


        // =========================================================
        // SET PROPERTY
        // =========================================================

        private static void SetPropertyValue(
            EmailInputControlInfo controlInfo,
            string text)
        {
            if (!controlInfo
                .Property
                .CanWrite)
            {
                return;
            }

            if (controlInfo
                    .Property
                    .PropertyType ==
                typeof(string))
            {
                controlInfo
                    .Property
                    .SetValue(
                        controlInfo.InputGroup,
                        text);

                return;
            }

            if (controlInfo
                    .Property
                    .PropertyType ==
                typeof(List<string>))
            {
                List<string> values =
                    text
                        .Replace(
                            "\r\n",
                            "\n")
                        .Split(
                            '\n',
                            StringSplitOptions
                                .RemoveEmptyEntries)
                        .Select(
                            value =>
                                value.Trim())
                        .Where(
                            value =>
                                !string
                                    .IsNullOrWhiteSpace(
                                        value))
                        .ToList();

                controlInfo
                    .Property
                    .SetValue(
                        controlInfo.InputGroup,
                        values);
            }
        }


        // =========================================================
        // CONTROL ENUMERATION
        // =========================================================

        private static
            IEnumerable<FrameworkElement>
            EnumerateInputElements(
                DependencyObject root)
        {
            if (root is
                FrameworkElement element)
            {
                yield return element;
            }

            if (root is Panel panel)
            {
                foreach (UIElement child
                         in panel.Children)
                {
                    foreach (
                        FrameworkElement descendant
                        in EnumerateInputElements(
                            child))
                    {
                        yield return
                            descendant;
                    }
                }

                yield break;
            }

            if (root is Border border &&
                border.Child is not null)
            {
                foreach (
                    FrameworkElement descendant
                    in EnumerateInputElements(
                        border.Child))
                {
                    yield return
                        descendant;
                }
            }
        }


        // =========================================================
        // RICH TEXT HELPERS
        // =========================================================

        private static bool
            ShouldUseRichTextEditor(
                string propertyName)
        {
            return
                RichTextPropertyNames
                    .Contains(
                        propertyName);
        }

        private static string GetRichTextValue(
            RichTextBox editor)
        {
            TextRange textRange =
                new TextRange(
                    editor.Document
                        .ContentStart,

                    editor.Document
                        .ContentEnd);

            if (string.IsNullOrWhiteSpace(
                    textRange.Text))
            {
                return string.Empty;
            }

            return
                RichTextPrefix +
                SerializeFlowDocument(
                    editor.Document);
        }

        private static string
            SerializeFlowDocument(
                FlowDocument document)
        {
            StringBuilder html =
                new StringBuilder();

            foreach (Block block
                     in document.Blocks)
            {
                html.Append(
                    SerializeBlock(
                        block));
            }

            return html.ToString();
        }

        private static string SerializeBlock(
    Block block)
        {
            if (block is Paragraph paragraph)
            {
                string content =
                    string.Concat(
                        paragraph
                            .Inlines
                            .Select(
                                SerializeInline));

                if (string.IsNullOrEmpty(
                        content))
                {
                    content = "<br />";
                }

                content =
                    ApplyTextElementFormatting(
                        content,
                        paragraph);

                return $"<p>{content}</p>";
            }

            if (block is
                System.Windows.Documents.List list)
            {
                string tag =
                    IsOrderedList(list)
                        ? "ol"
                        : "ul";

                StringBuilder html =
                    new StringBuilder();

                html.Append('<')
                    .Append(tag)
                    .Append('>');

                foreach (ListItem listItem
                         in list.ListItems)
                {
                    html.Append("<li>");

                    foreach (Block itemBlock
                             in listItem.Blocks)
                    {
                        html.Append(
                            SerializeBlock(
                                itemBlock));
                    }

                    html.Append("</li>");
                }

                html.Append("</")
                    .Append(tag)
                    .Append('>');

                return html.ToString();
            }

            return string.Empty;
        }
        private static string SerializeInline(
    Inline inline)
        {
            if (inline is LineBreak)
            {
                return "<br />";
            }

            if (inline is Run run)
            {
                string content =
                    WebUtility.HtmlEncode(
                        run.Text);

                return ApplyTextElementFormatting(
                    content,
                    run);
            }

            if (inline is Span span)
            {
                string content =
                    string.Concat(
                        span
                            .Inlines
                            .Select(
                                SerializeInline));

                return ApplyTextElementFormatting(
                    content,
                    span);
            }

            return string.Empty;
        }

        // =========================================================
        // APPLY TEXT FORMATTING
        // =========================================================

        private static string ApplyTextElementFormatting(
            string content,
            TextElement element)
        {
            // Bold
            if (element.FontWeight.ToOpenTypeWeight() >=
                FontWeights.Bold.ToOpenTypeWeight())
            {
                content = $"<strong>{content}</strong>";
            }

            // Italic
            if (element.FontStyle == FontStyles.Italic)
            {
                content = $"<em>{content}</em>";
            }

            // Underline
            if (element is Inline inline &&
                HasUnderline(inline))
            {
                content = $"<u>{content}</u>";
            }

            return content;
        }

        private static bool HasUnderline(
            Inline inline)
        {
            if (inline.TextDecorations
                is null)
            {
                return false;
            }

            return
                inline
                    .TextDecorations
                    .Any(
                        decoration =>
                            decoration.Location ==
                            TextDecorationLocation
                                .Underline);
        }

        private static bool IsOrderedList(
            System.Windows.Documents.List list)
        {
            return
                list.MarkerStyle ==
                    TextMarkerStyle.Decimal ||

                list.MarkerStyle ==
                    TextMarkerStyle.LowerLatin ||

                list.MarkerStyle ==
                    TextMarkerStyle.UpperLatin ||

                list.MarkerStyle ==
                    TextMarkerStyle.LowerRoman ||

                list.MarkerStyle ==
                    TextMarkerStyle.UpperRoman;
        }


        // =========================================================
        // LOAD RICH TEXT
        // =========================================================

        private static void LoadRichTextValue(
            RichTextBox editor,
            string value)
        {
            editor.Document
                .Blocks
                .Clear();

            if (string.IsNullOrWhiteSpace(
                    value))
            {
                editor.Document
                    .Blocks
                    .Add(
                        new Paragraph());

                return;
            }

            if (!value.StartsWith(
                    RichTextPrefix,
                    StringComparison.Ordinal))
            {
                LoadPlainText(
                    editor.Document,
                    value);

                return;
            }

            string html =
                value.Substring(
                    RichTextPrefix.Length);

            try
            {
                LoadHtml(
                    editor.Document,
                    html);
            }
            catch
            {
                LoadPlainText(
                    editor.Document,
                    html);
            }

            if (editor.Document
                    .Blocks
                    .Count ==
                0)
            {
                editor.Document
                    .Blocks
                    .Add(
                        new Paragraph());
            }
        }

        private static void LoadPlainText(
            FlowDocument document,
            string value)
        {
            document.Blocks.Clear();

            string normalizedValue =
                value.Replace(
                    "\r\n",
                    "\n",
                    StringComparison.Ordinal);

            string[] paragraphs =
                normalizedValue.Split(
                    "\n\n",
                    StringSplitOptions.None);

            foreach (string paragraphText
                     in paragraphs)
            {
                Paragraph paragraph =
                    new Paragraph();

                string[] lines =
                    paragraphText.Split(
                        '\n');

                for (int index = 0;
                     index < lines.Length;
                     index++)
                {
                    if (index > 0)
                    {
                        paragraph
                            .Inlines
                            .Add(
                                new LineBreak());
                    }

                    paragraph
                        .Inlines
                        .Add(
                            new Run(
                                lines[index]));
                }

                document
                    .Blocks
                    .Add(
                        paragraph);
            }

            if (document
                    .Blocks
                    .Count ==
                0)
            {
                document
                    .Blocks
                    .Add(
                        new Paragraph());
            }
        }

        private static void LoadHtml(
    FlowDocument document,
    string html)
        {
            document.Blocks.Clear();

            // Normalize HTML line breaks for XML parsing.
            // Older content may contain <br>, while newer
            // content uses <br />.

            string normalizedHtml =
                Regex.Replace(
                    html,
                    @"<br\s*/?>",
                    "<br />",
                    RegexOptions.IgnoreCase);

            XElement root =
                XElement.Parse(
                    $"<root>{normalizedHtml}</root>",
                    LoadOptions.PreserveWhitespace);

            foreach (XNode node in root.Nodes())
            {
                if (node is XElement element)
                {
                    Block? block =
                        CreateBlockFromHtmlElement(
                            element);

                    if (block is not null)
                    {
                        document.Blocks.Add(
                            block);
                    }

                    continue;
                }

                if (node is XText text &&
                    !string.IsNullOrWhiteSpace(
                        text.Value))
                {
                    document.Blocks.Add(
                        new Paragraph(
                            new Run(
                                text.Value)));
                }
            }
        }


        // =========================================================
        // HTML -> FLOW DOCUMENT
        // =========================================================

        private static Block?
            CreateBlockFromHtmlElement(
                XElement element)
        {
            string tag =
                element
                    .Name
                    .LocalName
                    .ToLowerInvariant();

            if (tag == "p")
            {
                return
                    CreateParagraph(
                        element.Nodes());
            }

            if (tag == "ul" ||
                tag == "ol")
            {
                return
                    CreateList(
                        element,
                        ordered:
                            tag == "ol");
            }

            Paragraph fallbackParagraph =
                CreateParagraph(
                    element.Nodes());

            return
                fallbackParagraph;
        }

        private static Paragraph
            CreateParagraph(
                IEnumerable<XNode> nodes)
        {
            Paragraph paragraph =
                new Paragraph();

            foreach (XNode node
                     in nodes)
            {
                foreach (Inline inline in
                         CreateInlinesFromHtmlNode(
                             node))
                {
                    paragraph
                        .Inlines
                        .Add(
                            inline);
                }
            }

            return paragraph;
        }

        private static
            System.Windows.Documents.List
            CreateList(
                XElement element,
                bool ordered)
        {
            System.Windows.Documents.List list =
                new System.Windows.Documents.List
                {
                    MarkerStyle =
                        ordered
                            ? TextMarkerStyle.Decimal
                            : TextMarkerStyle.Disc
                };

            foreach (XElement itemElement in
                     element
                         .Elements()
                         .Where(
                             currentElement =>
                                 string.Equals(
                                     currentElement
                                         .Name
                                         .LocalName,

                                     "li",

                                     StringComparison
                                         .OrdinalIgnoreCase)))
            {
                ListItem listItem =
                    new ListItem();

                List<XElement> blockElements =
                    itemElement
                        .Elements()
                        .Where(
                            currentElement =>
                                IsBlockHtmlElement(
                                    currentElement
                                        .Name
                                        .LocalName))
                        .ToList();

                if (blockElements.Count > 0)
                {
                    foreach (
                        XElement blockElement
                        in blockElements)
                    {
                        Block? block =
                            CreateBlockFromHtmlElement(
                                blockElement);

                        if (block is not null)
                        {
                            listItem
                                .Blocks
                                .Add(
                                    block);
                        }
                    }
                }
                else
                {
                    listItem
                        .Blocks
                        .Add(
                            CreateParagraph(
                                itemElement
                                    .Nodes()));
                }

                if (listItem
                        .Blocks
                        .Count ==
                    0)
                {
                    listItem
                        .Blocks
                        .Add(
                            new Paragraph());
                }

                list.ListItems.Add(
                    listItem);
            }

            return list;
        }

        private static IEnumerable<Inline>
            CreateInlinesFromHtmlNode(
                XNode node)
        {
            if (node is XText text)
            {
                yield return
                    new Run(
                        text.Value);

                yield break;
            }

            if (node is not
                XElement element)
            {
                yield break;
            }

            string tag =
                element
                    .Name
                    .LocalName
                    .ToLowerInvariant();

            if (tag == "br")
            {
                yield return
                    new LineBreak();

                yield break;
            }

            Span span =
                new Span();

            if (tag == "strong" ||
                tag == "b")
            {
                span.FontWeight =
                    FontWeights.Bold;
            }

            if (tag == "em" ||
                tag == "i")
            {
                span.FontStyle =
                    FontStyles.Italic;
            }

            if (tag == "u")
            {
                span.TextDecorations =
                    TextDecorations.Underline;
            }

            foreach (XNode childNode
                     in element.Nodes())
            {
                foreach (Inline childInline in
                         CreateInlinesFromHtmlNode(
                             childNode))
                {
                    span
                        .Inlines
                        .Add(
                            childInline);
                }
            }

            yield return span;
        }

        private static bool
            IsBlockHtmlElement(
                string tagName)
        {
            return
                tagName.Equals(
                    "p",
                    StringComparison.OrdinalIgnoreCase) ||

                tagName.Equals(
                    "ul",
                    StringComparison.OrdinalIgnoreCase) ||

                tagName.Equals(
                    "ol",
                    StringComparison.OrdinalIgnoreCase);
        }


        // =========================================================
        // PROPERTY LABEL
        // =========================================================

        private static string
            ConvertPropertyNameToLabel(
                string propertyName)
        {
            if (string.IsNullOrWhiteSpace(
                    propertyName))
            {
                return string.Empty;
            }

            if (propertyName.Equals(
                    nameof(
                        CustomImageInputs
                            .ImageSource),
                    StringComparison.OrdinalIgnoreCase))
            {
                return
                    "Image";
            }

            if (propertyName.Equals(
                    nameof(
                        CustomHeaderInputs
                            .HeaderImageUrl),
                    StringComparison.OrdinalIgnoreCase))
            {
                return
                    "Header Image";
            }

            if (propertyName.Equals(
                    nameof(
                        CustomFooterInputs
                            .FooterLogoSource),
                    StringComparison.OrdinalIgnoreCase))
            {
                return
                    "Footer Logo";
            }

            string label =
                Regex.Replace(
                    propertyName,
                    "([a-z0-9])([A-Z])",
                    "$1 $2");

            return
                label.Replace(
                    "_",
                    " ");
        }


        // =========================================================
        // MULTILINE
        // =========================================================

        private static bool
            ShouldUseMultilineTextBox(
                string propertyName)
        {
            string[] multilinePropertyWords =
            {
                "Body",
                "Intro",
                "Text",
                "Subtitle",
                "Message",
                "Description"
            };

            return
                multilinePropertyWords
                    .Any(
                        word =>
                            propertyName.Contains(
                                word,
                                StringComparison
                                    .OrdinalIgnoreCase));
        }


        // =========================================================
        // BRUSH
        // =========================================================

        private static SolidColorBrush
            CreateBrush(
                byte red,
                byte green,
                byte blue)
        {
            return
                new SolidColorBrush(
                    Color.FromRgb(
                        red,
                        green,
                        blue));
        }


        // =========================================================
        // INTERNAL CONTROL STATE
        // =========================================================

        private sealed record
            EmailInputControlInfo(
                IEmailInputs InputGroup,
                PropertyInfo Property
            );

        private sealed record
            EmailImageControlInfo(
                IEmailInputs InputGroup,
                PropertyInfo Property,
                ImagePickerState State,
                bool HasDefaultImage
            );

        private sealed class
            ImagePickerState
        {
            public string DefaultValue
            {
                get;
            }

            public string DisplayValue
            {
                get;
                set;
            }

            public ImagePickerState(
                string defaultValue,
                string displayValue)
            {
                DefaultValue =
                    defaultValue;

                DisplayValue =
                    displayValue;
            }

            public string? EmbeddedValue { get; set; }
        }
    }
}
