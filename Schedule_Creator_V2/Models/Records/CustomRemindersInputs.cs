using Schedule_Creator_V2.Models.Interfaces;

namespace Schedule_Creator_V2.Models.Records;

public record CustomRemindersInputs(
    string RemindersLabel,
    string RemindersIntro,
    List<string> RemindersList) : IEmailInputs
{
    public string GetEmailTypeName() => "Reminders";
}
