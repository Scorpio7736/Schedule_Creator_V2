using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading;
using Schedule_Creator_V2.Navigation;

namespace Schedule_Creator_V2;

public partial class MainWindow
{
    private static void RegisterCliEnvironmentVariable()
    {
        const string name = "SCV2";

        try
        {
            string cliPath = Path.Combine(AppContext.BaseDirectory, "SCV2.exe");
            if (!File.Exists(cliPath))
            {
                Trace.TraceWarning("SCV2 CLI registration skipped: executable missing at {0}", cliPath);
                return;
            }

            // The current installation owns the per-user registration.
            // Repair stale values even when inherited or machine-level values exist.
            if (!string.Equals(Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User),
                    cliPath, StringComparison.OrdinalIgnoreCase))
            {
                Environment.SetEnvironmentVariable(name, cliPath, EnvironmentVariableTarget.User);
            }

            if (!string.Equals(Environment.GetEnvironmentVariable(name),
                    cliPath, StringComparison.OrdinalIgnoreCase))
            {
                Environment.SetEnvironmentVariable(name, cliPath, EnvironmentVariableTarget.Process);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Trace.TraceWarning("Could not register the SCV2 environment variable: {0}", ex.Message);
        }
    }

    private Task OpenPageAsync(string page, AddStaffPrefill? staff = null, EditStaffPrefill? edit = null,
        RemoveStaffSelection? staffSelection = null, AvailabilityPrefill? availability = null,
        BelayCertificationDraft? belay = null, DaysOffDraft? daysOff = null, DaysOffFilter? daysOffFilter = null,
        JobHoursDraft? jobHours = null, BuildScheduleDraft? buildSchedule = null, string? viewScheduleName = null,
        string? availableStaffEmailFilter = null, CustomEmailDraft? customEmail = null)
    {
        return page.ToLowerInvariant() switch
        {
            NavigationProtocol.Home => OpenHomeAsync(),
            NavigationProtocol.AddStaff => NavigateToPageAsync(new Add_Staff(staff)),
            NavigationProtocol.EditStaff => NavigateToPageAsync(new Edit_Staff(edit)),
            NavigationProtocol.RemoveStaff => NavigateToPageAsync(new Remove_Staff(staffSelection)),
            NavigationProtocol.AddAvailability => NavigateToPageAsync(new Add_Avail(availability)),
            NavigationProtocol.AddBelayCertification => NavigateToPageAsync(new Add_Belay_Cert(belay)),
            NavigationProtocol.AddDaysOff => NavigateToPageAsync(new Add_Days_Off(daysOff)),
            NavigationProtocol.RemoveDaysOff => NavigateToPageAsync(new Remove_Days_Off(daysOff)),
            NavigationProtocol.ViewDaysOff => NavigateToPageAsync(new View_Days_Off(daysOffFilter)),
            NavigationProtocol.JobHours => NavigateToPageAsync(new Add_Job_Settings(jobHours)),
            NavigationProtocol.BuildSchedule => NavigateToPageAsync(new Build_Schedule(buildSchedule)),
            NavigationProtocol.ViewSchedule => NavigateToPageAsync(new View_Schedule(viewScheduleName)),
            NavigationProtocol.StaffLookup => NavigateToPageAsync(new View_Staff(staffSelection)),
            NavigationProtocol.AvailableStaffEmails => NavigateToPageAsync(new View_Email_List(availableStaffEmailFilter)),
            NavigationProtocol.SendEmail => NavigateToPageAsync(new Send_Email(null, customEmail)),
            _ => throw new ArgumentOutOfRangeException(nameof(page), page, "Unknown page.")
        };
    }

    private Task OpenHomeAsync()
    {
        if (HomeDashboard.Visibility == System.Windows.Visibility.Visible)
        {
            PlayHomeAnimations();
            return Task.CompletedTask;
        }

        return NavigateHomeAsync();
    }

    private void StartNavigationListener()
    {
        var shutdown = new CancellationTokenSource();
        Closed += (_, _) => shutdown.Cancel();
        _ = ListenForNavigationAsync(shutdown);
    }

    private async Task ListenForNavigationAsync(CancellationTokenSource shutdown)
    {
        using (shutdown)
        {
            try
            {
                while (!shutdown.IsCancellationRequested)
                {
                    try
                    {
                        using var pipe = new NamedPipeServerStream(NavigationProtocol.EndpointName,
                            PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                        await pipe.WaitForConnectionAsync(shutdown.Token).ConfigureAwait(false);
                        await HandleNavigationRequestAsync(pipe, shutdown.Token).ConfigureAwait(false);
                    }
                    catch (IOException ex)
                    {
                        Debug.WriteLine(ex);
                        await Task.Delay(250, shutdown.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!shutdown.IsCancellationRequested)
                    {
                        // An idle client exceeded the request timeout.
                    }
                }
            }
            catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
            {
            }
        }
    }

    private async Task HandleNavigationRequestAsync(NamedPipeServerStream pipe, CancellationToken shutdown)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(shutdown);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        using var reader = new StreamReader(pipe, leaveOpen: true);
        using var writer = new StreamWriter(pipe, leaveOpen: true);

        string? request = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
        if (request is null)
        {
            return;
        }

        string page = request;
        AddStaffPrefill? staff = null;
        EditStaffPrefill? edit = null;
        RemoveStaffSelection? staffSelection = null;
        AvailabilityPrefill? availability = null;
        BelayCertificationDraft? belay = null;
        DaysOffDraft? daysOff = null;
        DaysOffFilter? daysOffFilter = null;
        JobHoursDraft? jobHours = null;
        BuildScheduleDraft? buildSchedule = null;
        string? viewScheduleName = null;
        string? availableStaffEmailFilter = null;
        CustomEmailDraft? customEmail = null;
        try
        {
            if (request.StartsWith(NavigationProtocol.AddStaffPrefillPrefix, StringComparison.Ordinal))
            {
                staff = JsonSerializer.Deserialize<AddStaffPrefill>(
                    request[NavigationProtocol.AddStaffPrefillPrefix.Length..]);
                page = NavigationProtocol.AddStaff;
            }
            else if (request.StartsWith(NavigationProtocol.EditStaffPrefillPrefix, StringComparison.Ordinal))
            {
                edit = JsonSerializer.Deserialize<EditStaffPrefill>(
                    request[NavigationProtocol.EditStaffPrefillPrefix.Length..]);
                if (edit is not { StaffId: > 0, Changes: not null })
                {
                    throw new JsonException();
                }

                page = NavigationProtocol.EditStaff;
            }
            else if (request.StartsWith(NavigationProtocol.RemoveStaffPrefillPrefix, StringComparison.Ordinal)
                || request.StartsWith(NavigationProtocol.StaffLookupPrefix, StringComparison.Ordinal))
            {
                int separator = request.IndexOf(' ');
                page = request[..separator];
                staffSelection = JsonSerializer.Deserialize<RemoveStaffSelection>(request[(separator + 1)..]);
                if (staffSelection is not { StaffId: > 0, Name: null }
                    && (staffSelection is not { StaffId: null } || string.IsNullOrWhiteSpace(staffSelection.Name)))
                {
                    throw new JsonException();
                }
            }
            else if (request.StartsWith(NavigationProtocol.AvailabilityPrefillPrefix, StringComparison.Ordinal))
            {
                availability = JsonSerializer.Deserialize<AvailabilityPrefill>(
                    request[NavigationProtocol.AvailabilityPrefillPrefix.Length..]);
                if (availability is not { Staff: not null, Ranges: not null }
                    || availability.Action is not ("add-fresh" or "add-to" or "reset")
                    || (availability.Action == "reset") != (availability.Ranges.Length == 0)
                    || availability.Ranges.Any(range => range is null || !Enum.IsDefined(range.Day) || range.Start >= range.End)
                    || (availability.Staff is not { StaffId: > 0, Name: null }
                        && (availability.Staff.StaffId is not null || string.IsNullOrWhiteSpace(availability.Staff.Name))))
                {
                    throw new JsonException();
                }

                page = NavigationProtocol.AddAvailability;
            }
            else if (request.StartsWith(NavigationProtocol.BelayCertificationPrefix, StringComparison.Ordinal))
            {
                belay = JsonSerializer.Deserialize<BelayCertificationDraft>(
                    request[NavigationProtocol.BelayCertificationPrefix.Length..]);
                if (belay is not { Staff: not null }
                    || (belay.CertifiedOn is null) != (belay.ExpiresOn is null)
                    || belay.CertifiedOn > belay.ExpiresOn
                    || (belay.Staff is not { StaffId: > 0, Name: null }
                        && (belay.Staff.StaffId is not null || string.IsNullOrWhiteSpace(belay.Staff.Name))))
                {
                    throw new JsonException();
                }

                page = NavigationProtocol.AddBelayCertification;
            }
            else if (request.StartsWith(NavigationProtocol.AddDaysOffPrefix, StringComparison.Ordinal)
                || request.StartsWith(NavigationProtocol.RemoveDaysOffPrefix, StringComparison.Ordinal))
            {
                int separator = request.IndexOf(' ');
                page = request[..separator];
                daysOff = JsonSerializer.Deserialize<DaysOffDraft>(request[(separator + 1)..]);
                if (daysOff is not { Staff: not null, Reason: not null }
                    || daysOff.Start > daysOff.End || daysOff.Reason.Length > Services.Database.DatabaseDaysOff.MaxReasonLength
                    || (page == NavigationProtocol.RemoveDaysOff && daysOff.Reason.Length != 0)
                    || (daysOff.Staff is not { StaffId: > 0, Name: null }
                        && (daysOff.Staff.StaffId is not null || string.IsNullOrWhiteSpace(daysOff.Staff.Name))))
                {
                    throw new JsonException();
                }
            }
            else if (request.StartsWith(NavigationProtocol.ViewDaysOffPrefix, StringComparison.Ordinal))
            {
                daysOffFilter = JsonSerializer.Deserialize<DaysOffFilter>(
                    request[NavigationProtocol.ViewDaysOffPrefix.Length..]);
                if (daysOffFilter is null || (daysOffFilter.Staff is null) == (daysOffFilter.Date is null)
                    || (daysOffFilter.Staff is { } selector && selector is not { StaffId: > 0, Name: null }
                        && (selector.StaffId is not null || string.IsNullOrWhiteSpace(selector.Name))))
                {
                    throw new JsonException();
                }

                page = NavigationProtocol.ViewDaysOff;
            }
            else if (request.StartsWith(NavigationProtocol.JobHoursPrefix, StringComparison.Ordinal))
            {
                jobHours = JsonSerializer.Deserialize<JobHoursDraft>(request[NavigationProtocol.JobHoursPrefix.Length..]);
                if (jobHours is not { IsValid: true })
                {
                    throw new JsonException();
                }

                page = NavigationProtocol.JobHours;
            }
            else if (request.StartsWith(NavigationProtocol.BuildSchedulePrefix, StringComparison.Ordinal))
            {
                buildSchedule = JsonSerializer.Deserialize<BuildScheduleDraft>(
                    request[NavigationProtocol.BuildSchedulePrefix.Length..]);
                if (buildSchedule is not { Templates: not null, ExcludedStaffIds: not null }
                    || string.IsNullOrWhiteSpace(buildSchedule.Name)
                    || buildSchedule.Name.Trim().Length > Services.Scheduling.ScheduleService.MaxScheduleNameLength
                    || buildSchedule.Templates.Length > Services.ScheduleGeneratorService.MaxShiftsPerDay
                    || buildSchedule.Templates.Any(shift => shift is null || shift.startTime >= shift.endTime
                        || !Enum.IsDefined(shift.shiftType))
                    || buildSchedule.ExcludedStaffIds.Any(id => id <= 0)
                    || (!buildSchedule.Generate && (buildSchedule.Templates.Length > 0 || buildSchedule.ExcludedStaffIds.Length > 0)))
                {
                    throw new JsonException();
                }

                page = NavigationProtocol.BuildSchedule;
            }
            else if (request.StartsWith(NavigationProtocol.ViewSchedulePrefix, StringComparison.Ordinal))
            {
                viewScheduleName = JsonSerializer.Deserialize<string>(request[NavigationProtocol.ViewSchedulePrefix.Length..]);
                if (string.IsNullOrWhiteSpace(viewScheduleName)
                    || viewScheduleName.Trim().Length > Services.Scheduling.ScheduleService.MaxScheduleNameLength)
                {
                    throw new JsonException();
                }

                page = NavigationProtocol.ViewSchedule;
            }
            else if (request.StartsWith(NavigationProtocol.AvailableStaffEmailsPrefix, StringComparison.Ordinal))
            {
                availableStaffEmailFilter = JsonSerializer.Deserialize<string>(
                    request[NavigationProtocol.AvailableStaffEmailsPrefix.Length..]);
                if (availableStaffEmailFilter is null
                    || !NavigationProtocol.AvailableStaffEmailFilters.Contains(availableStaffEmailFilter))
                {
                    throw new JsonException();
                }

                page = NavigationProtocol.AvailableStaffEmails;
            }
            else if (request.StartsWith(NavigationProtocol.EmailDraftPrefix, StringComparison.Ordinal))
            {
                int presetStart = NavigationProtocol.EmailDraftPrefix.Length;
                bool preview = request.AsSpan(presetStart).StartsWith("preview ", StringComparison.Ordinal);
                if (preview)
                {
                    presetStart += "preview ".Length;
                }

                int separator = request.IndexOf(' ', presetStart);
                if (separator < 0)
                {
                    throw new JsonException();
                }

                string preset = request[presetStart..separator];
                string template = Services.Email.CustomEmailDraftService.GetTemplateName(preset) ?? throw new JsonException();
                customEmail = JsonSerializer.Deserialize<CustomEmailDraft>(request[(separator + 1)..]) ?? throw new JsonException();
                if (customEmail.Template != template || customEmail.OpenPreview != preview)
                {
                    throw new JsonException();
                }

                Services.Email.CustomEmailDraftService.Validate(customEmail,
                    requireComplete: customEmail.OpenPreview, requireRecipient: false);
                page = NavigationProtocol.SendEmail;
            }
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            await writer.WriteLineAsync("Invalid page prefill request.".AsMemory(), timeout.Token)
                .ConfigureAwait(false);
            await writer.FlushAsync(timeout.Token).ConfigureAwait(false);
            return;
        }

        string response = await Dispatcher.InvokeAsync(
                () => NavigateFromTerminalAsync(page, staff, edit, staffSelection, availability, belay, daysOff, daysOffFilter,
                    jobHours, buildSchedule, viewScheduleName, availableStaffEmailFilter, customEmail),
                System.Windows.Threading.DispatcherPriority.Normal, timeout.Token).Task.Unwrap()
            .WaitAsync(timeout.Token).ConfigureAwait(false);
        await writer.WriteLineAsync(response.AsMemory(), timeout.Token).ConfigureAwait(false);
        await writer.FlushAsync(timeout.Token).ConfigureAwait(false);
    }

    private async Task<string> NavigateFromTerminalAsync(string page, AddStaffPrefill? staff, EditStaffPrefill? edit,
        RemoveStaffSelection? staffSelection, AvailabilityPrefill? availability, BelayCertificationDraft? belay,
        DaysOffDraft? daysOff, DaysOffFilter? daysOffFilter, JobHoursDraft? jobHours, BuildScheduleDraft? buildSchedule,
        string? viewScheduleName, string? availableStaffEmailFilter, CustomEmailDraft? customEmail)
    {
        if (!NavigationProtocol.Pages.ContainsKey(page))
        {
            return "Unknown page.";
        }

        if (_isNavigating)
        {
            return "SCV2 is already navigating. Try again.";
        }

        try
        {
            if (WindowState == System.Windows.WindowState.Minimized)
            {
                WindowState = System.Windows.WindowState.Normal;
            }

            Activate();
            if (customEmail?.OpenPreview == true)
            {
                var editor = new Send_Email(null, customEmail);
                await NavigateToPageAsync(editor);
                editor.ShowDraftPreview(this);
            }
            else
            {
                await OpenPageAsync(page, staff, edit, staffSelection, availability, belay, daysOff, daysOffFilter,
                    jobHours, buildSchedule, viewScheduleName, availableStaffEmailFilter, customEmail);
            }

            return NavigationProtocol.Success;
        }
        catch (KeyNotFoundException ex)
        {
            return ex.Message;
        }
        catch (InvalidOperationException ex) when (buildSchedule is not null)
        {
            return ex.Message;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            return $"SCV2 could not open {NavigationProtocol.Pages[page]}.";
        }
    }
}
