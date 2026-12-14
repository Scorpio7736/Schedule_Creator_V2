using Schedule_Creator_V2.Models.Enums;

using Schedule_Creator_V2.ExtensionMethods;

namespace Schedule_Creator_V2.Models
{
    public record Staff(int id, string fName, string mName, string lName, Positions position, string email, bool isBelayCertified, DateOnly? certifiedOn, DateOnly? expiresOn)
    {
        public string displayName => $"{fName} {lName}";
        public string displayPosition => (Enum.IsDefined(position) ? position : Positions.Unknown).GetDescription();
        public string certRange => $"{certifiedOn} - {expiresOn}";

        internal bool MatchesDirectorySearch(string query) =>
            displayName.Contains(query, StringComparison.OrdinalIgnoreCase)
            || string.Join(" ", new[] { fName, mName, lName }.Where(part => !string.IsNullOrWhiteSpace(part)))
                .Contains(query, StringComparison.OrdinalIgnoreCase)
            || email.Contains(query, StringComparison.OrdinalIgnoreCase)
            || displayPosition.Contains(query, StringComparison.OrdinalIgnoreCase)
            || position.ToString().Contains(query, StringComparison.OrdinalIgnoreCase);
    };
}
