using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Schedule_Creator_V2.Models.Enums;
using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Records;

namespace Schedule_Creator_V2.Navigation;

internal sealed record AddStaffPrefill(
    string? FirstName, string? MiddleName, string? LastName, Positions? Position, string? Email);

internal sealed record EditStaffPrefill(int StaffId, AddStaffPrefill Changes);
internal sealed record RemoveStaffSelection(int? StaffId, string? Name)
{
    internal Staff Resolve(IEnumerable<Staff> staff)
    {
        var matches = staff.Where(member => StaffId is int id
            ? member.id == id
            : string.Equals(member.displayName, Name, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
        return matches.Count switch
        {
            1 => matches[0],
            0 => throw new KeyNotFoundException($"No staff member found for {Name ?? $"ID {StaffId}"}."),
            _ => throw new KeyNotFoundException($"Multiple staff members match '{Name}'. Use --staff-id.")
        };
    }
}
internal sealed record AvailabilityRange(DayOfWeek Day, TimeOnly Start, TimeOnly End);
internal sealed record AvailabilityPrefill(string Action, RemoveStaffSelection Staff, AvailabilityRange[] Ranges);
internal sealed record DaysOffDraft(RemoveStaffSelection Staff, DateOnly Start, DateOnly End, string Reason);
internal sealed record DaysOffFilter(RemoveStaffSelection? Staff, DateOnly? Date);
internal sealed record CustomEmailDraft(string? Subject, string? Body, string? Heading, string? Greeting,
    RemoveStaffSelection[] To, RemoveStaffSelection[] Cc, Dictionary<string, string>? Appearance = null,
    CustomEmailSectionDraft[]? Sections = null, string Template = "Custom", string[]? Jobs = null,
    string[]? ToAddresses = null, string[]? CcAddresses = null, ScheduleAnnouncementDraft? Schedule = null,
    bool OpenPreview = false, MassEmailRecipientPrefill[]? MassRecipients = null,
    TowerBallScoreDraft[]? TowerBallScores = null, string? SecretSantaEventTime = null);
internal sealed record TowerBallScoreDraft(int StaffId, string Score);
internal sealed record MassEmailRecipientPrefill(string Email, string FirstName);
internal sealed record CustomEmailSectionDraft(string Name, Dictionary<string, string[]> Inputs);
internal sealed record ScheduleAnnouncementDraft(string? Name, DateOnly? StartDate, DateOnly? EndDate);
internal sealed record BuildScheduleDraft(string Name, bool Generate, AutoGenShiftTemplate[] Templates, int[] ExcludedStaffIds);
internal sealed record JobHoursDraft(string Action, JobSettings[] Hours, DayOfWeek[] Days)
{
    internal bool IsValid => Hours is not null && Days is not null && (Action switch
    {
        "set" => Hours.Length > 0 && Days.Length == 0
            && Hours.All(row => row is not null && Enum.IsDefined(row.dayOfWeek) && row.openingTime < row.closingTime)
            && Hours.Select(row => row.dayOfWeek).Distinct().Count() == Hours.Length,
        "remove" => Hours.Length == 0 && Days.Length > 0
            && Days.All(day => Enum.IsDefined(day)) && Days.Distinct().Count() == Days.Length,
        "reset" => Hours.Length == 0 && Days.Length == 0,
        _ => false
    });
}
internal sealed record BelayCertificationDraft(RemoveStaffSelection Staff, DateOnly? CertifiedOn, DateOnly? ExpiresOn)
{
    internal static readonly DateOnly DefaultCertifiedOn = new(2000, 1, 1);
    internal static readonly DateOnly DefaultExpiresOn = new(2100, 1, 1);
    internal bool IsCertified => CertifiedOn.HasValue;
}

internal static class NavigationProtocol
{
    internal const string Home = "home";
    internal const string AddStaff = "add-staff";
    internal const string AddStaffPrefillPrefix = AddStaff + " ";
    internal const string EditStaff = "edit-staff";
    internal const string EditStaffPrefillPrefix = EditStaff + " ";
    internal const string RemoveStaff = "remove-staff";
    internal const string RemoveStaffPrefillPrefix = RemoveStaff + " ";
    internal const string AddAvailability = "add-availability";
    internal const string AvailabilityPrefillPrefix = AddAvailability + " ";
    internal const string AddBelayCertification = "add-belay-certification";
    internal const string BelayCertificationPrefix = AddBelayCertification + " ";
    internal const string AddDaysOff = "add-days-off";
    internal const string AddDaysOffPrefix = AddDaysOff + " ";
    internal const string RemoveDaysOff = "remove-days-off";
    internal const string RemoveDaysOffPrefix = RemoveDaysOff + " ";
    internal const string ViewDaysOff = "view-days-off";
    internal const string ViewDaysOffPrefix = ViewDaysOff + " ";
    internal const string JobHours = "job-hours";
    internal const string JobHoursPrefix = JobHours + " ";
    internal const string BuildSchedule = "build-schedule";
    internal const string BuildSchedulePrefix = BuildSchedule + " ";
    internal const string ViewSchedule = "view-schedule";
    internal const string ViewSchedulePrefix = ViewSchedule + " ";
    internal const string StaffLookup = "staff-lookup";
    internal const string StaffLookupPrefix = StaffLookup + " ";
    internal const string AvailableStaffEmails = "available-staff-emails";
    internal const string AvailableStaffEmailsPrefix = AvailableStaffEmails + " ";
    internal const string NoAvailability = "No Availability";
    internal static IReadOnlyList<string> AvailableStaffEmailFilters { get; } = Array.AsReadOnly(
        new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday", NoAvailability });
    internal const string SendEmail = "send-email";
    internal const string EmailDraftPrefix = SendEmail + " ";

    internal static IReadOnlyDictionary<string, string> Pages { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [Home] = "Home",
            [AddStaff] = "Add Staff",
            [EditStaff] = "Edit Staff",
            [RemoveStaff] = "Remove Staff",
            [AddAvailability] = "Add Availability",
            [AddBelayCertification] = "Add Belay Certification",
            [AddDaysOff] = "Add Days Off",
            [RemoveDaysOff] = "Remove Days Off",
            [ViewDaysOff] = "View Days Off",
            [JobHours] = "Job Hours",
            [BuildSchedule] = "Build Schedule",
            [ViewSchedule] = "View Schedule",
            [StaffLookup] = "Staff Lookup",
            [AvailableStaffEmails] = "Available Staff Emails",
            [SendEmail] = "Send Email",
        };

    internal const string Success = "OK";

    internal static string EndpointName { get; } = GetEndpointName();

    private static string GetEndpointName()
    {
        using var process = Process.GetCurrentProcess();
        string directory = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory).ToUpperInvariant();
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(directory)));
        return $"SCV2.Navigation.{process.SessionId}.{hash}";
    }
}
