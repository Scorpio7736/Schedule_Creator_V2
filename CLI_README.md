# Schedule Creator CLI reference

Use this page-to-command map to find the current CLI entry point before changing a desktop workflow. The [CLI dispatcher](SCV2.Cli/Program.cs) defines the public commands. [Desktop navigation](Schedule_Creator_V2/Views/MainWindow.Navigation.cs) maps page names and prefill requests to editors.

- `SCV2 open …` opens or prefills a desktop page. Review and save changes in the editor.
- Terminal write commands that prompt for confirmation accept a final `--y` to proceed or `--n` to cancel.
- Use `--staff-id 27` or, where supported, `--name "Avery Chen"` to select one staff member. Names must resolve uniquely. Staff search and roster filters can return multiple matches.
- Quote values containing spaces. Staff availability, Job Hours, and schedule shifts use 24-hour `HH:mm` times. Date flags use `YYYY-MM-DD`.
- Run `SCV2 --help` for the supported email presets, position names, interview job titles, and options. For commands that support private input, use `--input-json -` or `--input-json <file>` to keep sensitive values out of the command line. See the [README](README.md#keep-private-details-out-of-cli-arguments) for the JSON format.

## Home and Staff

| Page or editor | Input or action | CLI |
|---|---|---|
| Home | Open the dashboard | `SCV2 open home` |
| Home | List pages the CLI can open | `SCV2 pages` |
| Staff | Open the directory | `SCV2 open staff-lookup` |
| Staff | Open the directory with a search applied | `SCV2 open staff-lookup --search "Shift Lead"`. Matches names, email addresses, and positions. |
| Staff | Search by name, email, or position | `SCV2 staff list --search "Shift Lead" --json` |
| Staff | Search by partial name | `SCV2 staff list --name "Avery"` |
| Staff | Filter by belay status | `SCV2 staff list --belay expiring-soon`. Also accepts `active`, `expired`, and `uncertified`. Expiring soon includes today through 30 days from today. |
| Staff | Open a selected profile | `SCV2 open staff-lookup --staff-id 27` or `SCV2 open staff-lookup --name "Avery Chen"` |
| Staff | Read one profile | `SCV2 staff lookup --staff-id 27 --json`. Repeat `--field` to select fields, for example `--field email --field availability`. |
| New Staff | Open or prefill the editor | `SCV2 open add-staff` with optional profile flags below |
| New Staff | Save a staff member | `SCV2 staff add --first-name Avery --last-name Chen --position Shift_Lead --email "avery@example.com"` |
| Edit Profile | Open a prefilled editor | `SCV2 open edit-staff --staff-id 27 --email "avery@example.com"` |
| Edit Profile | Save selected changes | `SCV2 staff edit --staff-id 27 --email "avery@example.com"` |
| Remove Staff | Open the confirmation workflow | `SCV2 open remove-staff --staff-id 27` or use `--name` |
| Remove Staff | Remove a staff member | `SCV2 staff remove --staff-id 27` or use `--name` |

The Staff directory shows each person’s position beneath their name. Their email address appears in the profile. With `open remove-staff`, select **Delete Staff Member** to start removal. The app asks for confirmation unless you previously chose **Don't ask again this session**.

| Profile field | Add or Edit flag | Lookup field |
|---|---|---|
| First name | `--first-name "Avery"` | `first-name` |
| Middle name | `--middle-name "Lee"` | `middle-name` |
| Last name | `--last-name "Chen"` | `last-name` |
| Job position | `--position Shift_Lead` | `position` |
| Student email | `--email "avery@example.com"` | `email` |
| Staff ID | `--staff-id 27` selects the record for editing | `staff-id` |
| Weekly availability | See Availability below | `availability` |
| Belay status and dates | See Belay Certification below | `belay-certified`, `certified-on`, `expires-on` |

## Availability and Belay Certification

| Editor | Input or action | CLI |
|---|---|---|
| Availability | Staff member | `--staff-id 27` or `--name "Avery Chen"` |
| Availability | Day, start, and end | Repeat `--range Monday=09:00-12:00` for append or replace. |
| Availability | Read saved ranges | `SCV2 staff lookup --staff-id 27 --field availability --json` |
| Availability | Open a proposed change | `SCV2 open add-availability add-to --staff-id 27 --range Monday=09:00-12:00`. Also supports `add-fresh` and `reset`. |
| Availability | Append ranges | `SCV2 availability add-to --staff-id 27 --range Monday=09:00-12:00` |
| Availability | Replace all ranges | `SCV2 availability add-fresh --staff-id 27 --range Monday=09:00-12:00` |
| Availability | Remove one exact saved range | `SCV2 availability remove --staff-id 27 --range Monday=09:00-12:00` |
| Availability | Clear all ranges | `SCV2 availability reset --staff-id 27` |
| Belay Certification | Staff member | `--staff-id 27` or `--name "Avery Chen"` |
| Belay Certification | Certification and expiration dates | `--certified-on 2026-12-14 --expires-on 2027-12-14` |
| Belay Certification | Open with dates prefilled | `SCV2 open add-belay-certification set --staff-id 27 --certified-on 2026-12-14 --expires-on 2027-12-14` |
| Belay Certification | Save certification | `SCV2 belay set --staff-id 27 --certified-on 2026-12-14 --expires-on 2027-12-14` |
| Belay Certification | Remove certification | `SCV2 belay remove --staff-id 27` or `SCV2 open add-belay-certification remove --staff-id 27` to use the editor |

## Scheduling

| Page | Input or action | CLI |
|---|---|---|
| Job Hours | Open or list saved hours | `SCV2 open job-hours` or `SCV2 job-hours list` |
| Job Hours | Day, opening time, and closing time | Repeat `--range Monday=09:00-17:00`. Use `SCV2 open job-hours set --range Monday=09:00-17:00` to prefill or `SCV2 job-hours set --range Monday=09:00-17:00` to save. |
| Job Hours | Remove days | `SCV2 job-hours remove --day Monday --day Tuesday`. Insert `open` before `job-hours` to prefill the editor. |
| Job Hours | Clear the week | `SCV2 job-hours reset` or `SCV2 open job-hours reset` |
| New Schedule | Open the editor with a draft name | `SCV2 open new-schedule --name "Winter Week 1"` |
| New Schedule | Day, start, end, and assigned staff ID | `SCV2 schedule create --name "Winter Week 1" --shift Monday=14:45-18:15=27`. Repeat `--shift` for each assignment. |
| Auto Generate Schedule | Shift type, start, and end | Repeat `--shift leadership=14:45-17:45` or `--shift any-staff=14:45-18:15`. Omit shift templates to use the defaults. |
| Auto Generate Schedule | Exclude staff | Repeat `--exclude-staff-id 27`. |
| Auto Generate Schedule | Open generated assignments for review | `SCV2 open new-schedule generate --name "Winter Week 1" --shift any-staff=14:45-18:15` |
| Auto Generate Schedule | Generate and save | `SCV2 schedule generate --name "Winter Week 1" --shift any-staff=14:45-18:15` |
| Build or Auto Generate | Preview without saving | Add `--dry-run` to `schedule create` or `schedule generate`. |
| Schedules | Open the page or list schedules in the terminal | `SCV2 open schedules` or `SCV2 schedule list --json` |
| Schedules | Select a saved schedule | `SCV2 open schedules --name "Winter Week 1"` or `SCV2 schedule view --name "Winter Week 1"` |
| Schedules | Download Schedule Image | `SCV2 schedule export --name "Winter Week 1" --out ".\winter.png"`. Use `--save-dialog` to choose the output path interactively. |
| Schedules | Delete Schedule | `SCV2 schedule delete --name "Winter Week 1"` |
| Schedules | Read one schedule as JSON | `SCV2 schedule view --name "Winter Week 1" --json`. Returns the name and shifts with day, times, and staff ID and name. |
| Saved schedule | Add or remove a shift | `SCV2 schedule edit --name "Winter Week 1" --add-shift Monday=14:45-18:15=27` or use `--remove-shift` with the exact saved shift. |
| Saved schedule | Replace a shift assignment or change its time | `SCV2 schedule edit --name "Winter Week 1" --replace-shift Monday=14:45-18:15=27 Monday=15:00-18:15=42` |
| Saved schedule | Copy to a new schedule | `SCV2 schedule copy --name "Winter Week 1" --new-name "Winter Week 2"` |
| Saved schedule | Rename | `SCV2 schedule rename --name "Winter Week 1" --new-name "January Week 1"` |

`SCV2 open build-schedule` and `SCV2 open view-schedule` still work with the same options. Edit operations run in argument order. To target an unassigned shift, use `=unassigned` in place of the staff ID. Removal or replacement requires a unique exact match. Use a final `--dry-run` with edit, copy, or rename to review the result before writing it.

## Send Email

### Recipients and message fields

| Input or action | CLI |
|---|---|
| Open the composer | `SCV2 open send-email` |
| Select a preset | `SCV2 open send-email <preset>` |
| Expand or collapse every Email Information section | `SCV2 open send-email <preset> --collapse-all` or `SCV2 open send-email <preset> --expand-all` |
| Choose a recipient mode | `SCV2 open send-email <preset> --recipient-mode staff` or `SCV2 open send-email <preset> --recipient-mode mass` |
| Filter composer recipients by weekday | `SCV2 open send-email --day Friday` |
| Preselect a Custom theme | `SCV2 open send-email custom --theme lets-glow`. The same flag applies to `email draft custom`, `email send custom`, and `email mass custom`. |
| Open a preset with a weekday filter | `SCV2 open send-email <preset> --day Thursday --collapse-all`. Hover over the Times cell to see any truncated ranges. |
| Find staff with no saved availability | `SCV2 open send-email --no-availability` or `SCV2 email recipients --no-availability` |
| List weekday matches | `SCV2 email recipients --day Friday --json` |
| List people available for the entire shift | `SCV2 email recipients --shift Friday=14:45-18:15 --json`. One saved range must cover the whole shift. |
| Add weekday or no-availability matches to To | `--to-availability Friday` or `--to-availability none` with terminal drafts, Outlook drafts, direct sends, and mass drafts. Exact-shift filtering is available through `email recipients`. |
| Staff To and Cc | Use `--to "Avery Chen"` or `--to-id 27` for To and `--cc "Jordan Rivera"` or `--cc-id 42` for Cc. Repeat to add recipients. |
| Direct To and Cc addresses | `--to-email "person@example.com"` and `--cc-email "person@example.com"` with `interview-offer` or direct `email send`. |
| Personalized Mass Email recipients | Repeat `--recipient "person@example.com" Avery` with `SCV2 email mass <preset>` or `SCV2 open send-email <preset>`. Terminal mass drafts also accept `--to-availability`. |
| Select shown / Clear all | Composer controls. Terminal commands select recipients through flags. |
| Subject, heading, greeting, and body | `--subject`, `--heading`, `--greeting`, `--body`. CLI body input is plain text. Rich-text editing is available in the app. |
| Header | `--organization`, `--header-label`, `--header-subtitle`, `--header-image` |
| Signature | `--signature-closing`, `--sender-name`, `--sender-title`, `--sender-organization`, `--sender-email`, `--sender-phone` |
| Footer | `--footer-organization`, `--footer-website-label`, `--footer-website-url`, `--footer-text`, `--footer-image` |
| Optional image section | `--section image`, `--image-source`, `--image-alt-text` |
| Optional announcements section | `--section announcements`, `--announcements-label`, `--announcements-intro`, repeatable `--announcement` |
| Optional request section | `--section request`, `--request-label`, `--request-title`, `--request-body`, `--request-button`, `--request-link` |
| Optional attachments section | `--section attachments`, `--attachments-label`, `--attachments-intro`, repeatable `--attachment`. Entries appear in the message body. Attach files in the mail client. |

The legacy `SCV2 open available-staff-emails` route still opens the combined composer and accepts `--day` or `--no-availability`. It does not appear in `SCV2 pages`.

### Preset-specific inputs

| Preset | Additional inputs |
|---|---|
| `custom` | Common message fields, optional sections, and `--theme <default\|lets-glow\|tower-of-power\|christmas>`. Terminal drafts require `--subject` and `--body`. |
| `interview-offer` | Repeat `--job "<job title>"`. Run `SCV2 --help` for the available titles. |
| `position-offer`, `position-rejection` | Common message fields. Terminal personalized mass drafts support subject, body, and heading. The position description has no dedicated CLI flags. |
| `welcome-to-the-climbing-tower-team` | Common message fields. |
| `secret-santa-reminder` | `--event-time "December 18, 6–8 PM"` |
| `announcements` | `--subject` and repeatable `--announcement`. Supports the announcements label and intro. |
| `tower-ball-score-update` | Repeat `--score 27=12` for staff ID and score. |
| `schedule-announcement` | `--schedule "Winter Week 1"` or `--image-source` with `--subject`. Use `--start-date` and `--end-date` together. |
| `next-semester-availability`, `lets-glow-requests`, `tower-of-power-requests` | Built-in request fields use the `--request-*` flags. |
| `lets-glow-schedule`, `tower-of-power-schedule` | Built-in image fields use `--image-source` and `--image-alt-text`. |
| `lets-glow-announcements`, `tower-of-power-announcements` | Built-in announcements fields use `--announcements-label`, `--announcements-intro`, and repeatable `--announcement`. |

### Email Preview and output

| Action | CLI |
|---|---|
| Open the composer and its preview | `SCV2 open send-email <preset> <inputs> --preview` |
| Open just the preview window | `SCV2 email draft <preset> <inputs> --preview-only` |
| Save an unsent local file | `SCV2 email draft <preset> <inputs> --out ".\draft.eml"` |
| Open an unsent draft in Outlook | `SCV2 email draft <preset> <inputs> --outlook`. Windows opens the file in the default `.eml` app. |
| Save directly to Outlook Drafts | `SCV2 email draft <preset> <inputs> --outlook-draft` |
| Save separate personalized files | `SCV2 email mass <preset> <inputs> --out-dir "."`. Omit `--out-dir` to open unsent drafts in Outlook. All presets are supported and use their usual required inputs. |
| Send directly | `SCV2 email send <preset> <inputs>` |

Place `--preview`, `--preview-only`, `--outlook`, or `--outlook-draft` last.

```powershell
SCV2 email draft custom --to-availability Friday --subject "Friday coverage" --body "Please confirm your shift." --outlook
```

