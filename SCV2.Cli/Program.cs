using SCV2.Cli;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Navigation;
using Schedule_Creator_V2.Services.Email;

return await PrivateCommandInput.RunAsync(args, RunCommandAsync);

static async Task<int> RunCommandAsync(string[] args)
{
    if (args.Length == 0 || args is ["--help"])
    {
        Console.WriteLine("Usage: SCV2 --help | pages | open <page> | staff <add|edit|remove|lookup|list> | availability <add-fresh|add-to|remove|reset>");
        Console.WriteLine("  SCV2 open add-staff [--first-name <name>] [--middle-name <name>] [--last-name <name>]");
        Console.WriteLine("                      [--position <position>] [--email <student-email>]");
        Console.WriteLine("  SCV2 open edit-staff --staff-id <id> [staff fields to prefill]");
        Console.WriteLine("  SCV2 open remove-staff [--staff-id <id> | --name <display-name>]");
        Console.WriteLine("  SCV2 open add-availability <add-fresh|add-to|reset> <staff selector> [--range ...]");
        Console.WriteLine("  SCV2 open add-belay-certification <set|remove> <staff selector> [dates]");
        Console.WriteLine("  SCV2 open job-hours [set --range Monday=09:00-17:00 | remove --day Monday | reset]");
        Console.WriteLine("  SCV2 open new-schedule [--name <name> | generate --name <name> [templates]]");
        Console.WriteLine("  SCV2 open schedules [--name <name>]");
        Console.WriteLine("       Also accepts build-schedule and view-schedule, respectively.");
        Console.WriteLine("  SCV2 open staff-lookup [--search <name, email, or position> | --name <display-name> | --staff-id <id>]");
        Console.WriteLine("  SCV2 open send-email [--day <weekday> | --no-availability]");
        Console.WriteLine("  SCV2 open send-email <preset> [preset options]");
        Console.WriteLine("       [--expand-all | --collapse-all] [--recipient-mode <staff|mass>] [--day <weekday> | --no-availability]");
        Console.WriteLine("       Repeat --recipient <email> <first-name> to prefill Mass Email recipients.");
        Console.WriteLine("       Email presets: " + string.Join(", ", CustomEmailDraftService.TemplateAliases));
        Console.WriteLine("       [--recipient <email> <first-name> ...] [--subject <text>] [--body <text>]");
        Console.WriteLine("  SCV2 open send-email custom [--to <display-name>] [--subject <text>] [--body <text>]");
        Console.WriteLine("       Custom theme for composer, draft, send, and mass: --theme <" +
            string.Join("|", EmailThemeService.CustomThemes.Select(theme => theme.Key)) + ">");
        Console.WriteLine("  SCV2 open send-email interview-offer [--to-email <address>] [--job <title>] [--body <text>]");
        Console.WriteLine("  SCV2 open send-email announcements [--to <display-name>] [--subject <text>] [--announcement <text>]");
        Console.WriteLine("  SCV2 open send-email schedule-announcement [--schedule <saved-name>] [--start-date YYYY-MM-DD --end-date YYYY-MM-DD]");
        Console.WriteLine("  SCV2 open send-email tower-ball-score-update [--score <staff-id>=<score> ...]");
        Console.WriteLine("  SCV2 staff add --first-name <name> [--middle-name <name>] --last-name <name>");
        Console.WriteLine("                 --position <position> --email <student-email> [--y]");
        Console.WriteLine("  SCV2 staff edit --staff-id <id> [staff fields to change] [--y]");
        Console.WriteLine("  SCV2 staff remove (--staff-id <id> | --name <display-name>) [--y|--n]");
        Console.WriteLine("  SCV2 staff lookup (--staff-id <id> | --name <display-name>) [--field <field> ...] [--json]");
        Console.WriteLine($"       Fields: {StaffCommand.LookupFields}");
        Console.WriteLine("  SCV2 staff list [--name <text>] [--search <name, email, or position>] [--json]");
        Console.WriteLine("                  [--belay active|expired|expiring-soon|uncertified] (expiring soon: next 30 days)");
        Console.WriteLine("  SCV2 availability <add-fresh|add-to> (--staff-id <id> | --name <display-name>)");
        Console.WriteLine("                    --range Monday=09:00-12:00 [--range ...] [--y|--n]");
        Console.WriteLine("  SCV2 availability reset (--staff-id <id> | --name <display-name>) [--y|--n]");
        Console.WriteLine("  SCV2 availability remove (--staff-id <id> | --name <display-name>) --range Monday=09:00-12:00 [--y|--n]");
        Console.WriteLine("  SCV2 belay set (--staff-id <id> | --name <display-name>)");
        Console.WriteLine("                 [--certified-on YYYY-MM-DD] [--expires-on YYYY-MM-DD] [--y|--n]");
        Console.WriteLine("  SCV2 belay remove (--staff-id <id> | --name <display-name>) [--y|--n]");
        Console.WriteLine("  SCV2 job-hours list");
        Console.WriteLine("  SCV2 job-hours set --range Monday=09:00-17:00 [--range ...] [--y|--n]");
        Console.WriteLine("  SCV2 job-hours remove --day Monday [--day ...] [--y|--n]");
        Console.WriteLine("  SCV2 job-hours reset [--y|--n]");
        Console.WriteLine("  SCV2 schedule generate --name <name> [--shift any-staff=14:45-18:15] [--exclude-staff-id <id>] [--dry-run|--y|--n]");
        Console.WriteLine("  SCV2 schedule create --name <name> --shift Monday=14:45-18:15=27 [--shift ...] [--dry-run|--y|--n]");
        Console.WriteLine("  SCV2 schedule list [--json] | schedule view --name <name> [--json]");
        Console.WriteLine("  SCV2 schedule edit --name <name> [--add-shift <shift>] [--remove-shift <shift>]");
        Console.WriteLine("                     [--replace-shift <old-shift> <new-shift>] [--dry-run|--y|--n]");
        Console.WriteLine("       Shift format: Monday=14:45-18:15=27 or Monday=14:45-18:15=unassigned.");
        Console.WriteLine("  SCV2 schedule <copy|rename> --name <existing-name> --new-name <new-name> [--dry-run|--y|--n]");
        Console.WriteLine("  SCV2 schedule delete --name <name> [--y|--n]");
        Console.WriteLine("  SCV2 schedule export --name <name> [--out <file.png> | --save-dialog]");
        Console.WriteLine("  SCV2 email mass <preset> [preset options]");
        Console.WriteLine("       --recipient <email> <first-name> [--recipient <email> <first-name> ...]");
        Console.WriteLine("       Or choose staff with --to-availability <weekday|none>.");
        Console.WriteLine("       [--subject <text>] [--body <text>] [--out-dir <existing-folder>]");
        Console.WriteLine("       Opens unsent drafts in Outlook by default. Custom requires --subject and --body.");
        Console.WriteLine("  SCV2 email recipients (--day <weekday> | --shift Friday=14:45-18:15 | --no-availability) [--json]");
        Console.WriteLine("  SCV2 email draft custom --to <display-name> --subject <text> --body <text> --out <file.eml>");
        Console.WriteLine("  SCV2 email draft secret-santa-reminder --to <display-name> --event-time <text> --out <file.eml>");
        Console.WriteLine("  SCV2 email send <preset> --to-email <address> [preset options]");
        Console.WriteLine("       Email draft and send commands accept --to-availability <weekday|none>, including Outlook drafts.");
        Console.WriteLine("  SCV2 email draft interview-offer --to-email <address> [--job <title>] [--body <text>] --out <file.eml>");
        Console.WriteLine("  SCV2 email draft announcements --to <display-name> --subject <text> --announcement <text> --out <file.eml>");
        Console.WriteLine("  SCV2 email draft schedule-announcement --to <display-name> --schedule <saved-name> --out <file.eml>");
        Console.WriteLine("  SCV2 email draft tower-ball-score-update --to <display-name> --score <staff-id>=<score> [--score ...] --out <file.eml>");
        Console.WriteLine("  SCV2 email draft next-semester-availability --to <display-name> --request-link <url> --out <file.eml>");
        Console.WriteLine("       Themed schedule, announcements, and requests presets accept --image-source, --announcement,");
        Console.WriteLine("       and --request-title/--request-body/--request-button/--request-link, respectively.");
        Console.WriteLine("       Use --input-json - or --input-json <file> in place of sensitive options.");
        Console.WriteLine("       Finish an email command with --preview, --preview-only, --outlook, or --outlook-draft instead of --out.");
        Console.WriteLine("       Schedule Announcement also accepts --image-source, --image-alt-text and the request fields below.");
        Console.WriteLine("       Interview Offer positions: " + string.Join(", ", Schedule_Creator_V2.Models.Records.InterviewJobCatalog.Jobs.Select(job => job.Title)));
        Console.WriteLine("       Custom options: --to-id <id>, --cc <display-name>, --cc-id <id>, --heading <text>, --greeting <text>");
        Console.WriteLine("       Custom layout: " + string.Join(", ", Schedule_Creator_V2.Services.Email.CustomEmailDraftService.AppearanceFlags));
        Console.WriteLine("       --headerimg is an alias for --header-image. Images accept a local file or HTTPS URL.");
        Console.WriteLine("       Add optional sections with repeatable --section <name>:");
        foreach (var (section, flags) in Schedule_Creator_V2.Services.Email.CustomEmailSections.Fields)
        {
            Console.WriteLine($"         {section}: {string.Join(", ", flags)}");
        }
        Console.WriteLine("       Repeat --announcement and --attachment for list entries.");
        Console.WriteLine($"  Positions: {string.Join(", ", Enum.GetNames<Positions>())}");
        return 0;
    }

    if (args is ["pages"])
    {
        foreach (var page in NavigationProtocol.Pages.Where(page => page.Key != NavigationProtocol.AvailableStaffEmails))
        {
            Console.WriteLine($"{page.Key}\t{page.Value}");
        }

        return 0;
    }

    if (args is ["staff", "add", .. var staffOptions])
    {
        return StaffCommand.Add(staffOptions);
    }

    if (args is ["staff", "edit", .. var editOptions])
    {
        return StaffCommand.Edit(editOptions);
    }

    if (args is ["staff", "remove", .. var removeOptions])
    {
        return StaffCommand.Remove(removeOptions);
    }

    if (args is ["staff", "lookup", .. var lookupOptions])
    {
        return StaffCommand.Lookup(lookupOptions);
    }

    if (args is ["staff", "list", .. var staffListOptions])
    {
        return StaffCommand.ListStaff(staffListOptions);
    }

    if (args is ["availability", var availabilityAction, .. var availabilityOptions])
    {
        return AvailabilityCommand.Run(availabilityAction, availabilityOptions);
    }

    if (args is ["belay", var belayAction, .. var belayOptions])
    {
        return BelayCommand.Run(belayAction, belayOptions);
    }

    if (args is ["job-hours", var jobHoursAction, .. var jobHoursOptions])
    {
        return JobHoursCommand.Run(jobHoursAction, jobHoursOptions);
    }

    if (args is ["schedule", "generate", .. var scheduleOptions])
    {
        return ScheduleCommand.Generate(scheduleOptions);
    }

    if (args is ["schedule", "create", .. var createScheduleOptions])
    {
        return ScheduleCommand.Create(createScheduleOptions);
    }

    if (args is ["schedule", ("list" or "view") and var scheduleAction, .. var scheduleReadOptions])
    {
        return ScheduleCommand.Read(scheduleAction, scheduleReadOptions);
    }

    if (args is ["schedule", ("edit" or "copy" or "rename") and var changeAction, .. var changeOptions])
    {
        return ScheduleCommand.Change(changeAction, changeOptions);
    }

    if (args is ["schedule", "delete", .. var scheduleDeleteOptions])
    {
        return ScheduleCommand.Delete(scheduleDeleteOptions);
    }

    if (args is ["schedule", "export", .. var scheduleExportOptions])
    {
        return ScheduleCommand.Export(scheduleExportOptions);
    }

    if (args is ["email", "mass", .. var massOptions])
    {
        return await CustomEmailCommand.OpenMassDraftsAsync(massOptions);
    }

    if (args is ["email", "recipients", .. var recipientOptions])
    {
        return CustomEmailCommand.ListRecipients(recipientOptions);
    }

    if (args is ["email", "send", var sendPreset, .. var sendOptions]
        && CustomEmailDraftService.GetTemplateName(sendPreset) is { } sendTemplate)
    {
        return CustomEmailCommand.Send(sendTemplate, sendOptions);
    }

    if (args is ["email", "draft", var emailPreset, .. var emailOptions]
        && CustomEmailDraftService.GetTemplateName(emailPreset) is { } emailTemplate)
    {
        if (!CustomEmailCommand.IsLaunchOption(emailOptions.LastOrDefault()))
        {
            return CustomEmailCommand.Export(emailTemplate, emailOptions);
        }

        args = ["open", "send-email", emailPreset, .. emailOptions];
    }

    if (args is not ["open", var pageName, .. var options])
    {
        Console.Error.WriteLine("Invalid command. Run SCV2 --help for usage.");
        return 2;
    }

    string normalizedPageName = NavigationProtocol.NormalizePageName(pageName);
    if (!NavigationProtocol.Pages.ContainsKey(normalizedPageName))
    {
        Console.Error.WriteLine($"Unknown page '{pageName}'. Run SCV2 pages for valid page names.");
        return 2;
    }

    string request = normalizedPageName;
    if (options.Length > 0)
    {
        try
        {
            switch (normalizedPageName)
            {
                case NavigationProtocol.AddStaff:
                    request = NavigationProtocol.AddStaffPrefillPrefix
                        + JsonSerializer.Serialize(StaffCommand.ParseFields(options));
                    break;
                case NavigationProtocol.EditStaff:
                    var (staffId, changes) = StaffCommand.SplitEditOptions(options);
                    var fields = StaffCommand.ParseFields(changes, allowEmptyMiddleName: true);
                    request = NavigationProtocol.EditStaffPrefillPrefix
                        + JsonSerializer.Serialize(new EditStaffPrefill(staffId, fields));
                    break;
                case NavigationProtocol.RemoveStaff:
                    var selection = StaffCommand.ParseSelection(options);
                    request = NavigationProtocol.RemoveStaffPrefillPrefix + JsonSerializer.Serialize(selection);
                    break;
                case NavigationProtocol.AddAvailability:
                    var availability = AvailabilityCommand.Parse(options[0], options[1..]);
                    request = NavigationProtocol.AvailabilityPrefillPrefix + JsonSerializer.Serialize(availability);
                    break;
                case NavigationProtocol.AddBelayCertification:
                    var belay = BelayCommand.Parse(options[0], options[1..]);
                    request = NavigationProtocol.BelayCertificationPrefix + JsonSerializer.Serialize(belay);
                    break;
                case NavigationProtocol.JobHours:
                    request = NavigationProtocol.JobHoursPrefix
                        + JsonSerializer.Serialize(JobHoursCommand.Parse(options[0], options[1..]));
                    break;
                case NavigationProtocol.BuildSchedule:
                    bool generate = options[0] == "generate";
                    request = NavigationProtocol.BuildSchedulePrefix
                        + JsonSerializer.Serialize(ScheduleCommand.Parse(generate ? options[1..] : options, generate));
                    break;
                case NavigationProtocol.ViewSchedule:
                    request = NavigationProtocol.ViewSchedulePrefix
                        + JsonSerializer.Serialize(ScheduleCommand.ParseViewName(options));
                    break;
                case NavigationProtocol.StaffLookup:
                    request = StaffCommand.BuildDirectoryRequest(options);
                    break;
                case NavigationProtocol.AvailableStaffEmails:
                case NavigationProtocol.SendEmail when options[0] is "--day" or "--no-availability":
                    string? filter = options switch
                    {
                        ["--no-availability"] => NavigationProtocol.NoAvailability,
                        ["--day", var day] => NavigationProtocol.AvailableStaffEmailFilters.FirstOrDefault(value =>
                            value != NavigationProtocol.NoAvailability && value.Equals(day, StringComparison.OrdinalIgnoreCase)),
                        _ => null
                    };
                    if (filter is null)
                    {
                        throw new ArgumentException("Choose --day Monday through Sunday or --no-availability.");
                    }

                    request = NavigationProtocol.AvailableStaffEmailsPrefix + JsonSerializer.Serialize(filter);
                    break;
                case NavigationProtocol.SendEmail:
                    string template = CustomEmailDraftService.GetTemplateName(options[0])
                        ?? throw new ArgumentException("Unknown email preset. Choose " + string.Join(", ", CustomEmailDraftService.TemplateAliases) + ".");
                    string? launch = options.Length > 1 && CustomEmailCommand.IsLaunchOption(options[^1]) ? options[^1] : null;
                    string[] emailFields = launch is null ? options[1..] : options[1..^1];
                    if (launch is "--preview-only" or "--outlook" or "--outlook-draft")
                    {
                        return CustomEmailCommand.Export(template, emailFields, launch);
                    }

                    request = NavigationProtocol.EmailDraftPrefix + (launch == "--preview" ? "preview " : string.Empty) + options[0] + " "
                        + JsonSerializer.Serialize(CustomEmailCommand.Parse(template, emailFields, launch: launch, allowGuiRecipients: launch is null).Draft);
                    break;
                default:
                    throw new ArgumentException("This page does not accept prefill options. Run SCV2 --help for usage.");
            }
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
    }

    try
    {
        // Serialize concurrent CLI launches so they cannot both start the desktop app.
        using var launchLock = new Mutex(false, NavigationProtocol.EndpointName + ".Launch");
        try
        {
            if (!launchLock.WaitOne(TimeSpan.FromSeconds(35)))
            {
                throw new TimeoutException("Another SCV2 command is still waiting for the desktop app.");
            }
        }
        catch (AbandonedMutexException)
        {
            // The previous owner exited. This command now owns the mutex.
        }

        try
        {
            using var pipe = new NamedPipeClientStream(".", NavigationProtocol.EndpointName,
                PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                pipe.Connect(500);
            }
            catch (TimeoutException)
            {
                string appPath = Path.Combine(AppContext.BaseDirectory, "Schedule_Creator_V2.exe");
                using var app = Process.Start(new ProcessStartInfo(appPath)
                {
                    WorkingDirectory = AppContext.BaseDirectory
                }) ?? throw new InvalidOperationException("Could not start the SCV2 desktop app.");
                var startup = Stopwatch.StartNew();
                while (!pipe.IsConnected)
                {
                    if (app.HasExited)
                    {
                        throw new InvalidOperationException(
                            $"The SCV2 desktop app exited before it was ready (exit code {app.ExitCode}).");
                    }

                    try
                    {
                        pipe.Connect(500);
                    }
                    catch (TimeoutException) when (startup.Elapsed < TimeSpan.FromSeconds(20))
                    {
                        // The desktop app is still starting.
                    }
                }
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var writer = new StreamWriter(pipe, leaveOpen: true);
            using var reader = new StreamReader(pipe, leaveOpen: true);
            writer.WriteLineAsync(request.AsMemory(), timeout.Token).GetAwaiter().GetResult();
            writer.FlushAsync(timeout.Token).GetAwaiter().GetResult();
            string? response = reader.ReadLineAsync(timeout.Token).AsTask().GetAwaiter().GetResult();
            if (response != NavigationProtocol.Success)
            {
                Console.Error.WriteLine(response ?? "The desktop app closed the connection before confirming navigation.");
                return 1;
            }

            string openedPage = normalizedPageName == NavigationProtocol.AvailableStaffEmails
                ? NavigationProtocol.SendEmail
                : normalizedPageName;
            Console.WriteLine($"Opened {NavigationProtocol.Pages[openedPage]}.");
            return 0;
        }
        finally
        {
            launchLock.ReleaseMutex();
        }
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException
        or OperationCanceledException or System.ComponentModel.Win32Exception or InvalidOperationException)
    {
        Console.Error.WriteLine(ex is TimeoutException or OperationCanceledException
            ? $"SCV2 did not complete navigation in time. {ex.Message}"
            : ex.Message);
        return 1;
    }
}
