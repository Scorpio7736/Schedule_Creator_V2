using Schedule_Creator_V2.Models;
using Schedule_Creator_V2.Models.Records;
using Microsoft.Data.SqlClient;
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

        internal static void ValidateScheduleChange(string action, string name, string target,
            IReadOnlyList<string> names, IReadOnlyList<ScheduleRow> original)
        {
            ValidateScheduleName(target);
            if (original.Count == 0 || original.Any(row => row.scheduleName != name))
            {
                throw new InvalidOperationException($"No uniquely named schedule found for '{name}'.");
            }

            if (action == "rename" && name == target)
            {
                throw new ArgumentException("Choose a different name for the schedule.");
            }

            if (action != "edit" && names.Any(saved => !(action == "rename" && saved == name)
                && string.Equals(saved.Trim(), target, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"A schedule named '{target}' already exists.");
            }
        }

        internal static void ChangeSchedule(string action, string name, string target,
            IReadOnlyList<ScheduleRow> original, IReadOnlyList<ScheduleRow> updated, IReadOnlyList<int> assignedIds)
        {
            using var transaction = new TransactionScope();
            foreach (int staffId in assignedIds)
            {
                // Staff deletion also locks Staff before writing to Schedule.
                if (DatabaseBase.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM [UWGB].[Staff] WITH (HOLDLOCK) WHERE id = @id;",
                    new SqlParameter("@id", staffId)) == 0)
                {
                    throw new InvalidOperationException($"Staff ID {staffId} no longer exists. No schedule changes were saved.");
                }
            }

            var names = LockScheduleNames();
            var current = GetSchedule(name);
            ValidateScheduleChange(action, name, target, names, current);
            var expectedCounts = original.GroupBy(row => row).ToDictionary(group => group.Key, group => group.Count());
            if (current.Count != original.Count || current.GroupBy(row => row)
                .Any(group => !expectedCounts.TryGetValue(group.Key, out int count) || count != group.Count()))
            {
                throw new InvalidOperationException($"'{name}' changed before saving. Read it again and retry.");
            }

            // Also check conflicts under the database's collation.
            if (action != "edit" && GetSchedule(target).Any(row => action != "rename" || row.scheduleName != name))
            {
                throw new InvalidOperationException($"A schedule named '{target}' already exists.");
            }

            if (action == "rename")
            {
                DatabaseBase.ExecuteNonQuery(
                    "UPDATE [UWGB].[Schedule] SET scheduleName = @target WHERE scheduleName = @source;",
                    new SqlParameter("@target", target), new SqlParameter("@source", name));
            }
            else
            {
                if (action == "edit")
                {
                    DatabaseDelete.DeleteScheduleByName(name);
                }

                foreach (var row in updated)
                {
                    DatabaseCreate.CreateSchedule(row with { scheduleName = target });
                }
            }

            transaction.Complete();
        }

        private static List<string> LockScheduleNames()
        {
            using var reader = DatabaseBase.ExecuteReader(
                "SELECT DISTINCT scheduleName FROM [UWGB].[Schedule] WITH (TABLOCKX, HOLDLOCK);");
            var names = new List<string>();
            while (reader.Read())
            {
                names.Add(reader.GetString(0));
            }

            return names;
        }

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
            if (LockScheduleNames().Any(saved => string.Equals(saved.Trim(), name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"A schedule named '{name}' already exists.");
            }

            foreach (ScheduleRow scheduleRow in rows)
            {
                DatabaseCreate.CreateSchedule(scheduleRow with { scheduleName = name });
            }

            transaction.Complete();
        }
    }
}
