# Schedule Creator V2 (SCV2)

**Schedule Creator V2** is a Windows desktop application built with **C#**, **.NET 8**, **WPF**, and **SQL Server LocalDB** to simplify employee scheduling and staff administration.

Inspired by real staffing and operational challenges at a university climbing tower, SCV2 brings staff records, availability, schedule creation, and employee communications into a single desktop workflow.

> **Project status:** Actively developed personal software project. Some workflows and integrations may still be evolving.

## Features

### Staff management

- Add, edit, view, and remove staff records.
- Store employee information and job-related qualifications.
- Manage recurring availability.
- View employee rosters and related information.

### Scheduling

- Configure work days and operating hours.
- Build and view named staff schedules.
- Use predefined shift templates for automatic schedule generation.
- Consider staff availability, excluded employees, and configured shift needs.
- Prioritize employees who have not yet received shifts and track assigned minutes as part of the generator's assignment logic.
- Export a schedule image for sharing.

Automatic generation is a scheduling aid, not a guarantee that every requested shift can be staffed. Results depend on available staff, the configured shift templates, and current application rules.

### Email builder

SCV2 includes an email-composition workflow for staff communications:

- Choose from email types such as schedules, staff training, belay certifications, and custom messages.
- Select recipients from staff records.
- Build themed HTML messages using reusable templates and configurable sections.
- Enter formatted content through WPF rich-text controls.
- Preview and validate email content.
- Package messages as **`.eml` files**, with support for embedded images and related assets.

The email subsystem produces message files for use with email clients; do not assume that every environment is configured for direct automatic sending.

## Technology stack

| Technology | Use |
| --- | --- |
| **C#** | Application and business logic |
| **.NET 8** | Windows desktop runtime |
| **WPF / XAML** | User interface and navigation |
| **SQL Server LocalDB** | Relational storage |
| **Microsoft.Data.SqlClient** | Parameterized SQL access |
| **SQL** | Database schema and CRUD queries |
| **HTML / CSS** | Email templates and themes |
| **xUnit** | Unit and integration-oriented tests |
| **Visual Studio** | Primary development environment |

## Getting started

### Requirements

- **Windows**
- **Visual Studio** with the **.NET desktop development** workload, or the .NET 8 SDK
- **SQL Server Express LocalDB** (instance name `MSSQLLocalDB` in the current configuration)
- Access to NuGet for initial dependency restoration

### Clone and build

1. Clone the repository:

   ```powershell
   git clone https://github.com/Scorpio7736/Schedule_Creator_V2.git
   ```

2. Open `Schedule_Creator_V2.sln` in Visual Studio.
3. Confirm that the .NET 8 SDK and LocalDB are installed.
4. Review the connection strings in `Schedule_Creator_V2/App.config` for your local environment.
5. Restore packages, build the solution, and run the `Schedule_Creator_V2` project.

Or build from PowerShell:

```powershell
dotnet build Schedule_Creator_V2.sln
```

The application targets `net8.0-windows` and requires Windows for normal WPF execution.

### Open pages from PowerShell

After the desktop app checks its database on startup, it registers the adjacent `SCV2.exe` as the Windows user environment variable `SCV2` if the variable is absent. Open a new PowerShell session to use it:

```powershell
& $env:SCV2 --help
& $env:SCV2 pages
```

Building the solution puts `SCV2.exe` beside the desktop executable. From the repository root after a Debug build, run:

```powershell
$scv2 = '.\Schedule_Creator_V2\bin\Debug\net8.0-windows\SCV2.exe'
& $scv2 --help
& $scv2 pages
& $scv2 open build-schedule
& $scv2 open add-staff --first-name Test --last-name Testing
```

`open` uses the running desktop app from the same build folder or starts it if needed. It returns exit code `0` after the app confirms navigation, `2` for invalid commands or page names, and `1` if navigation fails.

Add Staff also accepts `--middle-name`, `--position`, and `--email`. You can supply any subset of the fields. Review the prefilled form and select **Add Staff Member** to save it.

For Edit Staff, include `--staff-id` and any fields you want to prefill:

```powershell
& $scv2 open edit-staff --staff-id 26 --position "Shift Lead"
```

The app selects that staff member and shows the proposed edits. Review the form and select **Save Changes** to update the database.

### Add a staff member from PowerShell

The `staff add` command writes to the database configured for the desktop app and can run with the app closed. The database must already exist.

```powershell
& $scv2 staff add --first-name Test --middle-name Morgan --last-name Testing --position Attendant --email test.testing@example.com
```

The command shows the record and asks `Continue [Y/N]: `. Enter `Y` to write or `N` to cancel. Append `--y` to skip the prompt, including when running from automation. The warning appears either way. Exit code `0` means the insert succeeded, `2` means the arguments were invalid, and `1` means the command was cancelled, required confirmation, or encountered an error.

### Edit a staff member from PowerShell

Use `staff edit` with the staff ID and any of `--first-name`, `--middle-name`, `--last-name`, `--position`, or `--email`. Fields you omit keep their current values. Pass an empty value to `--middle-name` to clear it.

```powershell
& $scv2 staff edit --staff-id 42 --position "Shift Lead" --email updated@example.com
```

The command shows the ID and proposed changes before asking `Continue [Y/N]: `. Append `--y` to skip the prompt. The desktop app can stay closed.

### Remove a staff member from PowerShell

```powershell
& $scv2 open remove-staff --name "Test Testing"
& $scv2 staff remove --staff-id 26 --n
```

The first command opens **Remove Test Testing** for the matching staff member. You can also use `--staff-id`. Select **Delete Staff Member** to start removal. The app asks for confirmation unless you previously chose **Don't ask again this session**.

The second command cancels the removal. You can also use `staff remove --name "Test Testing"` when the display name matches exactly one record. Omit `--n` for the `Continue [Y/N]: ` prompt, or replace it with `--y` to confirm without a prompt. Removal deletes the staff record and availability, and leaves their scheduled shifts unassigned.

### Change staff availability from PowerShell

```powershell
& $scv2 availability add-fresh --staff-id 27 --range Monday=09:00-12:00 --range Wednesday=13:00-16:00
& $scv2 availability add-to --staff-id 27 --range Friday=10:00-14:00
& $scv2 availability remove --staff-id 27 --range Friday=10:00-14:00
& $scv2 availability reset --staff-id 27
```

`add-fresh` replaces all saved ranges, `add-to` adds ranges, `remove` deletes one range that exactly matches the day and both times, and `reset` clears all ranges. You can use `--name "Test Testing"` in place of `--staff-id 27` if the display name is unique. Each command supports `Continue [Y/N]: ` or a final `--y` to proceed or `--n` to cancel.

Use these commands to review the same changes in the app before selecting **Save Availability**:

```powershell
& $scv2 open add-availability add-fresh --name "Availability Tester" --range Monday=09:00-12:00
& $scv2 open add-availability add-to --name "Availability Tester" --range Friday=10:00-14:00
& $scv2 open add-availability reset --name "Availability Tester"
```

### Set or remove belay certification

```powershell
& $scv2 open add-belay-certification set --name "Availability Tester" --certified-on 2026-12-01 --expires-on 2027-12-01
& $scv2 open add-belay-certification remove --name "Availability Tester"
& $scv2 belay set --name "Availability Tester" --certified-on 2026-12-01 --expires-on 2027-12-01
& $scv2 belay remove --name "Availability Tester"
```

The GUI commands select the staff member and prepare the form. Use **Save Certification** or **Remove Certification** to apply the change. The terminal commands prompt `Continue [Y/N]: ` and accept a final `--y` to proceed or `--n` to cancel. Each command also accepts `--staff-id <id>`. Omitting a date when setting a certification uses the app's default of `2000-01-01` for certification and `2100-01-01` for expiration. Removal clears both dates.

### Job hours

```powershell
& $scv2 open job-hours
& $scv2 open job-hours set --range Monday=09:00-17:00
& $scv2 open job-hours remove --day Monday
& $scv2 open job-hours reset

& $scv2 job-hours list
& $scv2 job-hours set --range Monday=09:00-17:00
& $scv2 job-hours remove --day Monday
& $scv2 job-hours reset
```

The GUI commands open the Job Hours page and show any proposed changes for review before saving. Terminal `set` updates the specified days, `remove` clears the specified days, and `reset` clears the whole week. Repeat `--range` or `--day` to change multiple days. Terminal writes prompt `Continue [Y/N]: ` and accept a final `--y` or `--n`.

### Build a schedule

```powershell
& $scv2 open build-schedule --name "Winter Draft"
& $scv2 open build-schedule generate --name "Winter Draft"
& $scv2 schedule generate --name "Winter Draft" --dry-run
& $scv2 schedule generate --name "Winter Draft"
```

The first GUI command fills the schedule name for manual editing. The second generates shifts in the builder for review before you click **Save Schedule**. The terminal previews shifts and reports unassigned shifts. A final `--dry-run` previews only. To save from the terminal, answer `Y` at `Continue [Y/N]: ` or append `--y`. Append `--n` to cancel.

Generation uses the app's default shift templates and saved Job Hours. To supply your own templates, repeat `--shift` with values such as `leadership=14:45-17:45` and `any-staff=14:45-18:15`. Add `--exclude-staff-id <id>` for each staff member to exclude.

### Create a schedule with manual assignments

To create a schedule with explicit staff assignments from the CLI, repeat
`--shift <weekday>=<start>-<end>=<staff-id>`. Times use 24-hour `HH:mm` format.

```powershell
& $scv2 schedule create --name "Winter Week 1" --shift Monday=14:45-18:15=27 --shift Friday=14:45-18:15=42 --dry-run
```

Remove `--dry-run` to save after confirmation, or use `--y` to confirm in the command.

### View a saved schedule

```powershell
& $scv2 schedule list
& $scv2 open view-schedule --name "Winter Schedule"
& $scv2 schedule view --name "Winter Schedule"
```

Use a name from `schedule list`. The GUI opens the selected saved schedule. The terminal prints each shift's day, hours, and assigned staff, with open shifts marked **Unassigned**. These commands are read-only.

To delete a saved schedule and its shifts, run:

```powershell
& $scv2 schedule delete --name "Winter Schedule"
```

The CLI prompts for confirmation. Append `--y` to confirm explicitly or `--n` to cancel.

To save a PNG without opening the app:

```powershell
& $scv2 schedule export --name "Winter Schedule" --out ".\winter-schedule.png"
```

Omit `--out` to save a PNG named after the schedule in the current directory. The command prints the full output path and preserves existing files. In the GUI, use **Download Image** on the View Schedule page.

To choose the folder and filename in Windows Save As, use `--save-dialog` in place of `--out`:

```powershell
& $scv2 schedule export --name "Winter Schedule" --save-dialog
```

### Look up a staff member

Use `staff list` to browse staff IDs, names, positions, and email addresses. The
optional `--name` filter matches part of a name. Use `--search` to match names,
email addresses, or positions. Combine it with `--belay active`, `expired`,
`expiring-soon`, or `uncertified` to include certification expiration dates.
`expiring-soon` includes certifications expiring today through 30 days from today.

```powershell
& $scv2 staff list --name "Avery" --json
& $scv2 staff list --search "Shift Lead" --belay expiring-soon
& $scv2 open staff-lookup --search "Shift Lead"
```

```powershell
& $scv2 open staff-lookup --name "Availability Tester"
& $scv2 staff lookup --name "Availability Tester"
& $scv2 staff lookup --name "Availability Tester" --json
```

These commands read staff details, belay status, and weekly availability. Use `--staff-id <id>` instead of `--name` if the display name is shared.

Use one `--field` for a single value or repeat it to select multiple values. Omit it for the full record.

```powershell
& $scv2 staff lookup --name "Availability Tester" --field email
& $scv2 staff lookup --staff-id 27 --field position --field availability --json
```

Fields are `staff-id`, `first-name`, `middle-name`, `last-name`, `position`, `email`, `belay-certified`, `certified-on`, `expires-on`, and `availability`.

### Open Send Email with an availability filter

```powershell
& $scv2 open send-email --day Friday
& $scv2 open send-email --no-availability
```

The composer opens with the requested recipient filter applied. Use **Select shown** or choose recipients individually. Run `open send-email` without a filter to start with all staff. Existing `open available-staff-emails` commands still work as shortcuts to the composer.

Use `email recipients` to review matching names, email addresses, and saved time ranges in the terminal.

```powershell
& $scv2 email recipients --day Friday --json
& $scv2 email recipients --shift Friday=14:45-18:15 --json
& $scv2 email recipients --no-availability
```

`--shift` matches staff with a saved range that covers the entire shift.

### Draft a custom email

```powershell
& $scv2 open send-email custom --to "Availability Tester" --subject "Tower update" --body "Thanks for covering Friday."
& $scv2 email draft custom --to "Availability Tester" --subject "Tower update" --body "Thanks for covering Friday." --out ".\tower-update.eml"
```

For headless `email draft` and `email send`, use `--to-availability Friday` to add staff with saved Friday availability to To, or `--to-availability none` for staff without saved availability. The filter can be combined with explicit recipients. An empty match stops the command.

```powershell
& $scv2 email draft custom --to-availability Friday --subject "Friday coverage" --body "Please confirm your shift." --out ".\friday.eml"
```

Use `email mass` with the same filter to create a separate personalized draft for
each matching staff member. Supply an existing `--out-dir` to save the drafts as
`.eml` files, or omit it to open the unsent drafts in Outlook.

```powershell
& $scv2 email mass custom --to-availability Friday --subject "Friday coverage" --body "Please confirm your shift." --out-dir .
```

The GUI opens the Custom editor with the supplied fields for review. The terminal creates an unsent `.eml` file without opening a mail client. Repeat `--to` or `--cc` for multiple staff. Use `--to-id` or `--cc-id` to select by staff ID. `--heading` and `--greeting` override the template defaults. The heading defaults to the subject.

### Keep private details out of CLI arguments

Use a UTF-8 JSON document with one `arguments` array. Put each flag and value in a separate string, in the same order as the regular CLI options. For example, save this in a file you control:

```json
{"arguments":["--to","Sample Staff","--subject","Sample update","--body","Line one\nLine two","--out","draft.eml"]}
```

```powershell
SCV2 email draft custom --input-json .\draft-input.json
& {
    $OutputEncoding = [System.Text.UTF8Encoding]::new($false)
    Get-Content -Raw -Encoding UTF8 .\draft-input.json | SCV2 email draft custom --input-json -
}
```

Private input is available for email draft, send, and mass commands, email and supported staff-related GUI prefills, and staff, availability, and belay writes. For database writes, append `--y` after `--input-json <file-or->` only after approving the operation. Use `--n` to cancel. SCV2 reports a generic result so command output does not repeat private fields. JSON files, generated drafts, and agent conversations can still contain the original data.

Both commands also accept:

- Header: `--organization`, `--header-label`, `--header-subtitle`, `--header-image` (alias `--headerimg`).
- Signature: `--signature-closing`, `--sender-name`, `--sender-title`, `--sender-organization`, `--sender-email`, `--sender-phone`.
- Footer: `--footer-organization`, `--footer-website-label`, `--footer-website-url`, `--footer-text`, `--footer-image`.

Image flags accept a local image file or an HTTPS URL. SCV2 previews show a placeholder for linked images. Embedded images still display.

Add one or more optional sections with repeated `--section <name>`. Each section can appear once. Its input flags can appear anywhere in the command.

| Section | Input flags |
| --- | --- |
| `image` | `--image-source`, `--image-alt-text` |
| `announcements` | `--announcements-label`, `--announcements-intro`, repeatable `--announcement` |
| `request` | `--request-label`, `--request-title`, `--request-body`, `--request-button`, `--request-link` |
| `attachments` | `--attachments-label`, `--attachments-intro`, repeatable `--attachment` |

```powershell
& $scv2 open send-email custom --subject "Tower update" --section announcements --announcement "Training is Friday" --section request --request-title "Please RSVP"
& $scv2 email draft custom --to "Availability Tester" --subject "Tower update" --body "Updates for this week." --section attachments --attachment "Training handout.pdf" --out ".\tower-update.eml"
```

The Attachments section lists filenames in the body. Attach files separately in the mail client. A terminal Image section requires `--image-source`, and a Request button requires both its text and link.

### Draft an Interview Offer

```powershell
& $scv2 open send-email interview-offer --to-email "applicant@example.com" --job "Climbing Tower Attendant" --greeting "Hi Alex,"
& $scv2 email draft interview-offer --to-email "applicant@example.com" --job "Climbing Tower Attendant" --greeting "Hi Alex," --body "Are you available for a 30-minute interview on December 10 at 2 PM Central?" --out ".\interview-offer.eml"
```

Repeat `--job` for multiple positions. Use `--to-email` or `--cc-email` for applicants or other recipients outside the staff roster. The staff name and ID flags still work. The preset supplies its default subject, header, body, and position when you omit them. Review the invitation availability placeholders in the default body or replace the body with `--body` before using the draft. Terminal export creates an unsent `.eml`.

### Draft an Announcements email

```powershell
& $scv2 open send-email announcements --to "Availability Tester" --subject "Tower updates" --announcement "Training is Friday." --announcement "Check the new schedule."
& $scv2 email draft announcements --to "Availability Tester" --subject "Tower updates" --announcement "Training is Friday." --out ".\announcements.eml"
```

Repeat `--announcement` to replace the preset's sample list. Use `--announcements-label` or `--announcements-intro` to override the section heading and introduction. Terminal export requires a subject, a To recipient, and at least one announcement. The GUI can open the preset with any of those fields left for you to fill in.

### Draft a Schedule Announcement

```powershell
& $scv2 open send-email schedule-announcement --to "Availability Tester" --schedule "Fall 26 - Draft 1" --start-date 2026-12-07 --end-date 2026-12-13
& $scv2 email draft schedule-announcement --to "Availability Tester" --schedule "Fall 26 - Draft 1" --start-date 2026-12-07 --end-date 2026-12-13 --out ".\schedule-announcement.eml"
```

`--schedule` fills the default subject and renders the saved schedule as an embedded PNG. You can instead supply `--image-source` and your own `--subject`. The date flags replace the subtitle placeholders. Use `--request-link` to activate the preset's **View Schedule** button. The built-in image and request fields need no `--section` flag. Terminal export creates an unsent draft.

### Draft a Tower Ball Score Update

```powershell
& $scv2 open send-email tower-ball-score-update --score '42=12' --score '57=9' --preview
& $scv2 email draft tower-ball-score-update --to-id 42 --score '42=12' --score '57=9' --out '.\tower-ball.eml'
```

Repeat `--score '<staff-id>=<score>'` once per player. The email resolves player names from the staff roster and lists them in the order supplied. Recipients are selected separately with `--to` or `--to-id`. You can open the editor with an empty score list, while preview and export require at least one score.

### Choose how to open an email draft

Finish an `open send-email <preset>` command with one of these flags:

- `--preview` opens the SCV2 editor and its preview window.
- `--preview-only` opens only the preview window. The command finishes when you close it.
- `--outlook` opens an unsent message through the same Windows `.eml` association as **Generate Email**. Use Outlook (new) as the default app for `.eml` files.

To open an Outlook draft addressed to staff with saved Friday availability, put `--outlook` last.

```powershell
SCV2 email draft custom --to-availability Friday --subject "Friday coverage" --body "Please confirm your shift." --outlook
```

These options also work with `email draft <preset>` in place of `--out`. Preview modes can run without recipients. Outlook requires a To recipient.

Email previews require the Microsoft Edge WebView2 Runtime. They display embedded images and formatting with external requests and link navigation blocked.

SCV2 creates a private temporary `.eml` only for the file-based Outlook handoff. Temporary drafts become eligible for cleanup after 24 hours. Cleanup runs when the desktop app starts and when SCV2 prepares another Outlook handoff. Explicit exports stay where you saved them.

### Save directly to Outlook Drafts

```powershell
SCV2 email draft custom --to "Availability Tester" --subject "Tower update" --body "Thanks for covering Friday." --outlook-draft
```

For initial setup, register an Entra public-client application with the mobile and desktop redirect URI `http://localhost` and Microsoft Graph delegated `Mail.ReadWrite` permission. Set `SCV2_OUTLOOK_CLIENT_ID` to the app's application ID. For a single-tenant app, also set `SCV2_OUTLOOK_TENANT_ID` to its directory ID. Account types must match the registration. See [Microsoft Graph interactive authentication](https://learn.microsoft.com/en-us/graph/sdks/choose-authentication-providers?tabs=csharp#interactive-provider).

Place `--outlook-draft` last. It works with both `email draft <preset>` and
`open send-email <preset>`, and requires a To recipient. If you omit
`SCV2_OUTLOOK_TENANT_ID`, sign-in uses the `common` tenant. For a PowerShell
session, set `$env:SCV2_OUTLOOK_CLIENT_ID` to your registration's application ID
before invoking the command.

The command asks you to sign in through your browser, then saves the unsent draft in that account's Outlook **Drafts** folder. Use `--outlook-draft` in place of `--out` or `--outlook`. See [Microsoft Graph create message](https://learn.microsoft.com/en-us/graph/api/user-post-messages?view=graph-rest-1.0).

### Send directly from the CLI

Add Microsoft Graph's delegated `Mail.Send` permission to the same Entra app registration used for Outlook Drafts and grant consent. Set `SCV2_OUTLOOK_CLIENT_ID` and, for a single-tenant app, `SCV2_OUTLOOK_TENANT_ID`. The command opens browser sign-in and submits from the signed-in mailbox.

```powershell
SCV2 email send custom --to-email "your-address@example.com" --subject "CLI test" --body "Testing direct sending."
```

Replace the example address with your own for the first send. Use `--to-email` and `--cc-email` for email addresses, or use the preset's staff selection options. A success message confirms Microsoft Graph accepted the request for sending. Check Sent Items and the receiving inbox to verify the test. See [Microsoft Graph sendMail](https://learn.microsoft.com/en-us/graph/api/user-sendmail?view=graph-rest-1.0).

### Database setup

The project includes SQL scripts and migration services for database creation and schema setup:

- `Queries/Migration/CreateDatabase.sql`
- `Queries/Migration/CreateSchemas.sql`
- `Queries/Migration/CreateTables.sql`

The database layer uses configured connection strings named `LocalDbConnection` and `LocalDbConnectionMaster`. A fresh installation needs a working LocalDB instance and an initialized database before features that read or write records can operate.

See the [database migration documentation](Schedule_Creator_V2/Queries/Migration/Queries_Migration_README.md) and [database service documentation](Schedule_Creator_V2/Services/Database/Services_Database_README.md) for implementation details. Use a development database when experimenting with migration or deletion routines.

## Typical workflow

1. **Configure operations:** Define operating days, hours, and job settings.
2. **Add staff:** Create employee records and maintain qualifications.
3. **Enter availability:** Record when employees can work.
4. **Build a schedule:** Assign shifts manually or generate a draft from shift templates.
5. **Review and adjust:** Check coverage, staffing conflicts, and operational requirements.
6. **Share information:** View/export schedules or prepare a themed staff email.

## Architecture

The project separates views, data models, database operations, scheduling services, and email-generation logic.

```text
Schedule_Creator_V2/
├── Schedule_Creator_V2.sln
├── Schedule_Creator_V2/
│   ├── App.xaml
│   ├── App.config
│   ├── Models/
│   │   ├── Enums/
│   │   ├── Records/
│   │   └── Objects/
│   ├── Views/
│   │   ├── Scheduling/
│   │   ├── Staff Management/
│   │   └── Insights/
│   ├── Services/
│   │   ├── Database/
│   │   ├── Scheduling/
│   │   └── Email/
│   ├── Queries/
│   │   ├── Create/
│   │   ├── Read/
│   │   ├── Update/
│   │   ├── Delete/
│   │   └── Migration/
│   └── ExtensionMethods/
└── Schedule_Creator_V2.Tests/
    └── Services/
        ├── DatabaseTests/
        └── EmailTests/
```

### Scheduling services

- **`ScheduleGeneratorService`** constructs schedule assignments using shift templates, availability, operating hours, exclusion rules, and fairness-oriented tracking.
- **`ScheduleService`** supports schedule operations.
- **`ScheduleImageExportService`** handles visual schedule export.

### Database services

- **`Database`** centralizes SQL connection and command execution.
- **`DatabaseCreate`**, **`DatabaseRead`**, **`DatabaseUpdate`**, and **`DatabaseDelete`** organize CRUD operations.
- **`DataMigragtion`** and migration scripts support database setup and changes.

The project uses SQL Server queries for staff, availability, job settings, and schedules.

### Email services

The email subsystem separates its responsibilities into several layers:

| Service | Responsibility |
| --- | --- |
| `EmailTypeService` | Configures supported email types |
| `EmailInputFormService` | Builds dynamic WPF input controls |
| `EmailRecipientService` | Manages message recipients |
| `EmailValidationService` | Validates required input |
| `EmailContentService` | Builds subject and HTML content |
| `RichTextHtmlConverter` | Converts supported WPF rich-text formatting into HTML |
| `EmlEmailService` | Packages email content and assets into `.eml` output |

The project also contains themed templates and styles, including **Let's Glow** and **Tower of Power**.

See the [email service documentation](Schedule_Creator_V2/Services/Email/Services_Email_README.md).

## Automated scheduling: design considerations

The generator includes rules for:

- Matching shifts to staff availability
- Trimming shift templates to configured operating hours
- Excluding selected staff
- Handling leadership and other shift categories
- Tracking assigned minutes across the generated schedule
- Prioritizing staff who have not yet been scheduled

Scheduling is a constraint-based problem. Availability may be limited, and no single generation approach can guarantee a fully staffed, perfectly fair result for every input. Review generated schedules before using them operationally.

## Testing

The repository includes an **xUnit** test project with coverage for database and email-related behaviors.

Areas represented in the tests include:

- Database connections, migrations, and CRUD operations
- Email input, recipient, theme, and type services
- Email validation and rendering
- Rich-text-to-HTML conversion
- `.eml` message packaging

Run tests on Windows with the .NET SDK:

```powershell
dotnet test Schedule_Creator_V2.sln
```

Some database tests may require LocalDB and an appropriate test database configuration. Review test fixtures before running tests against any existing database. The presence of tests does not imply that every current test passes or that every feature is fully covered.

## Current limitations and future improvements

SCV2 remains under development. Potential improvements include:

- More flexible constraint handling and scheduling preferences
- Better conflict explanation and coverage reporting
- Expanded scheduling algorithm tests
- More robust onboarding for initial database creation
- Improved error handling and validation
- Additional accessibility and interface refinements
- Streamlined publishing and distribution for Windows users

## Why I built it

SCV2 grew out of the real-world challenge of coordinating part-time student employees, availability, scheduling restrictions, and staff communications. It is a practical application of software engineering to an operational problem: translate requirements into data models, user interfaces, scheduling logic, persistence, and reusable services.

The project showcases experience in **desktop application development, relational database design, algorithmic problem-solving, automated testing, and software architecture**.

---

Developed by **Jack London** ([@Scorpio7736](https://github.com/Scorpio7736)).
