using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Services.Database;
using System.Transactions;
using DatabaseBase = Schedule_Creator_V2.Services.Database.Database;

namespace Schedule_Creator_V2.Services.Scheduling
{
    public static class ScheduleService
    {
        internal const int MaxScheduleNameLength = 50;

        internal static void ValidateScheduleName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxScheduleNameLength)
            {
                throw new ArgumentException($"Provide a schedule name of 1 to {MaxScheduleNameLength} characters.");
            }
        }

        // =========================================================
        // SCHEDULE NAMES
        // =========================================================

        public static IReadOnlyList<string>
            GetScheduleNames()
        {
            return DatabaseRead
                .ReadAllScheduleNames();
        }

        internal static string ResolveScheduleName(string name, IReadOnlyList<string> names)
        {
            string requested = name.Trim();
            return names.FirstOrDefault(saved => string.Equals(saved, requested, StringComparison.Ordinal))
                ?? names.FirstOrDefault(saved => string.Equals(saved, requested, StringComparison.OrdinalIgnoreCase))
                ?? throw new KeyNotFoundException($"No saved schedule named '{requested}'.");
        }


        public static bool ScheduleNameExists(
            string scheduleName)
        {
            if (string.IsNullOrWhiteSpace(
                    scheduleName))
            {
                return false;
            }

            string normalizedName =
                scheduleName.Trim();

            return GetScheduleNames()
                .Any(existingName =>
                    string.Equals(
                        existingName,
                        normalizedName,
                        StringComparison.OrdinalIgnoreCase));
        }


        // =========================================================
        // READ SCHEDULE
        // =========================================================

        public static List<ScheduleRow>
            GetSchedule(
                string scheduleName)
        {
            if (string.IsNullOrWhiteSpace(
                    scheduleName))
            {
                return new List<ScheduleRow>();
            }

            return DatabaseRead
                .ReadScheduleByScheduleName(
                    scheduleName.Trim());
        }


        // =========================================================
        // JOB SETTING DAYS
        // =========================================================

        public static List<DayOfWeek>
            GetConfiguredScheduleDays()
        {
            return DatabaseRead
                .ReadJobSettingsDays();
        }


        // =========================================================
        // STAFF
        // =========================================================

        public static Staff GetStaff(
            int staffId)
        {
            return DatabaseRead
                .ReadStaffByID(
                    staffId);
        }


        public static string GetStaffDisplayName(
            int staffId)
        {
            Staff staff =
                GetStaff(
                    staffId);

            return string.IsNullOrWhiteSpace(
                    staff.displayName)
                ? $"Staff ID: {staffId}"
                : staff.displayName;
        }


        // =========================================================
        // SAVE SCHEDULE
        // =========================================================

        public static void SaveSchedule(
            IEnumerable<ScheduleRow> scheduleRows)
        {
            ArgumentNullException.ThrowIfNull(
                scheduleRows);

            List<ScheduleRow> rows =
                scheduleRows.ToList();

            if (rows.Count == 0)
            {
                throw new InvalidOperationException(
                    "Cannot save an empty schedule.");
            }

            string name = rows[0].scheduleName;
            ValidateScheduleName(name);
            name = name.Trim();
            if (rows.Any(row => !string.Equals(row.scheduleName.Trim(), name, StringComparison.Ordinal)
                || row.startTime >= row.endTime))
            {
                throw new ArgumentException("All shifts must use the same schedule name and end after they start.");
            }

            using var transaction = new TransactionScope();
            using (var reader = DatabaseBase.ExecuteReader("SELECT DISTINCT scheduleName FROM [UWGB].[Schedule] WITH (TABLOCKX, HOLDLOCK);"))
            {
                while (reader.Read())
                {
                    if (string.Equals(reader.GetString(0).Trim(), name, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"A schedule named '{name}' already exists.");
                    }
                }
            }

            foreach (ScheduleRow scheduleRow in rows)
            {
                DatabaseCreate.CreateSchedule(scheduleRow with { scheduleName = name });
            }

            transaction.Complete();
        }
    }
}
