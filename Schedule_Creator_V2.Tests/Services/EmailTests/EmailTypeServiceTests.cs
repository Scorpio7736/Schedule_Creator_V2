using Schedule_Creator_V2.Models.Constants;
using Schedule_Creator_V2.Models.Records;
using Schedule_Creator_V2.Services.Email;

namespace Schedule_Creator_V2.Tests.Services.Email
{
    public sealed class EmailTypeServiceTests
    {
        // =========================================================
        // EMAIL TYPES
        // =========================================================

        [Fact]
        public void CreateEmailTypes_ReturnsSixteenEmailTypes()
        {
            // Act

            List<EmailType> result =
                EmailTypeService
                    .CreateEmailTypes();


            // Assert

            Assert.Equal(
                16,
                result.Count);
        }


        [Fact]
        public void CreateEmailTypes_ReturnsExpectedNames()
        {
            // Act

            List<EmailType> result =
                EmailTypeService
                    .CreateEmailTypes();


            // Assert

            string[] expected =
            {
                "Custom",
                "Interview Offer",
                "Position Offer",
                "Position Rejection",
                "(No Request) Welcome to the Climbing Tower Team",
                "Secret Santa Reminder",
                "Announcements",
                "Tower Ball Score Update",
                "Next Semester Availability",
                "Schedule Announcement",
                "Let's Glow Schedule",
                "Let's Glow Announcements",
                "Let's Glow Requests",
                "Tower of Power Schedule",
                "Tower of Power Announcements",
                "Tower of Power Requests"
            };

            Assert.Equal(expected, result.Select(email => email.displayName).ToArray());
        }

        [Fact]
        public void NextSemesterAvailability_RendersFormButtonWithoutDeadline()
        {
            var preset = GetEmailType("Next Semester Availability");
            int requestIndex = preset.inputs.FindIndex(input => input is CustomRequestInputs);
            var request = Assert.IsType<CustomRequestInputs>(preset.inputs[requestIndex]);
            Assert.Empty(request.RequestLink);
            preset.inputs[requestIndex] = request with
            {
                RequestLink = "https://example.com/availability"
            };

            string html = EmailContentService.BuildHtmlBody(preset);

            Assert.Contains("which days and times you can work at the Tower", html);
            Assert.Contains("id=\"requestButton\"", html);
            Assert.Contains("https://example.com/availability", html);
            Assert.DoesNotContain("[deadline]", html);
        }

        [Fact]
        public void SecretSantaReminder_RendersEditableRemindersWithChristmasTheme()
        {
            var preset = Assert.Single(EmailTypeService.CreateEmailTypes(),
                email => email.displayName == "Secret Santa Reminder");
            var reminders = Assert.Single(preset.inputs.OfType<CustomRemindersInputs>());
            Assert.Contains("[start time] to [end time]", reminders.RemindersList[0]);
            reminders.RemindersList[0] = "Bring a gift & a card in #0f5640.";

            int requestIndex = preset.inputs.FindIndex(input => input is CustomRequestInputs);
            var request = Assert.IsType<CustomRequestInputs>(preset.inputs[requestIndex]);
            preset.inputs[requestIndex] = request with { RequestLink = "https://example.com/secret-santa" };

            var html = EmailContentService.BuildHtmlBody(preset);

            Assert.Equal("XMas_Email_Template.html", preset.templateFileName);
            Assert.Equal("XMasStyles.css", EmailThemeService.GetStyleFile(preset));
            Assert.Contains("id=\"christmasEmail\"", html);
            Assert.Contains("bgcolor=\"#174635\"", html);
            Assert.Contains("bgcolor=\"#e8bd72\"", html);
            Assert.Contains("background-color: #9d263c !important", html);
            Assert.Contains("background-color: #f7efe5 !important", html);
            Assert.DoesNotContain("id=\"announcementsSection\"", html);
            Assert.Contains("id=\"requestSection\"", html);
            Assert.Contains("id=\"remindersSection\"", html);
            Assert.Contains("Bring a gift &amp; a card in #0f5640.", html);
            Assert.Contains("See Your Secret Santa Match", html);
            Assert.Contains("at the OAC", html);
            Assert.Contains("staff potluck", html);
            var footerLogo = System.Text.RegularExpressions.Regex.Match(
                html, "id=\"footerLogo\"\\s+src=\"([^\"]+)\"");
            Assert.Equal(EmailImageSources.XMas_FooterImage,
                System.Net.WebUtility.HtmlDecode(footerLogo.Groups[1].Value));
        }


        // =========================================================
        // CUSTOM
        // =========================================================

        [Fact]
        public void CreateEmailTypes_Custom_AllowsSectionEditing()
        {
            // Arrange

            EmailType custom =
                GetEmailType(
                    "Custom");


            // Assert

            Assert.True(
                custom.allowSectionEditing);
        }


        [Fact]
        public void CreateEmailTypes_Custom_ContainsRequiredBaseInputs()
        {
            // Arrange

            EmailType custom =
                GetEmailType(
                    "Custom");


            // Assert

            Assert.Contains(
                custom.inputs,
                input =>
                    input is EmailDetailsInputs);

            Assert.Contains(
                custom.inputs,
                input =>
                    input is CustomHeaderInputs);

            Assert.Contains(
                custom.inputs,
                input =>
                    input is CustomBodyInputs);

            Assert.Contains(
                custom.inputs,
                input =>
                    input is CustomSignatureInputs);

            Assert.Contains(
                custom.inputs,
                input =>
                    input is CustomFooterInputs);
        }


        // =========================================================
        // ANNOUNCEMENTS
        // =========================================================

        [Fact]
        public void CreateEmailTypes_Announcements_ContainsAnnouncementSection()
        {
            // Arrange

            EmailType announcements =
                GetEmailType(
                    "Announcements");


            // Assert

            Assert.Contains(
                announcements.inputs,
                input =>
                    input is
                        CustomAnnouncementsInputs);
        }


        [Fact]
        public void CreateEmailTypes_Announcements_DoesNotAllowSectionEditing()
        {
            // Arrange

            EmailType announcements =
                GetEmailType(
                    "Announcements");


            // Assert

            Assert.False(
                announcements
                    .allowSectionEditing);
        }


        // =========================================================
        // WELCOME
        // =========================================================

        [Fact]
        public void CreateEmailTypes_Welcome_HasExpectedSubject()
        {
            // Arrange

            EmailType welcome =
                GetEmailType(
                    "(No Request) Welcome to the Climbing Tower Team");

            EmailDetailsInputs details =
                welcome.inputs
                    .OfType<EmailDetailsInputs>()
                    .Single();


            // Assert

            Assert.Equal(
                "Welcome to the Climbing Tower Team",
                details.Subject);
        }


        // =========================================================
        // SCHEDULE ANNOUNCEMENT
        // =========================================================

        [Fact]
        public void CreateEmailTypes_ScheduleAnnouncement_ContainsImageSection()
        {
            // Arrange

            EmailType schedule =
                GetEmailType(
                    "Schedule Announcement");


            // Assert

            Assert.Contains(
                schedule.inputs,
                input =>
                    input is CustomImageInputs);
        }


        [Fact]
        public void CreateEmailTypes_ScheduleAnnouncement_ContainsRequestSection()
        {
            // Arrange

            EmailType schedule =
                GetEmailType(
                    "Schedule Announcement");


            // Assert

            Assert.Contains(
                schedule.inputs,
                input =>
                    input is CustomRequestInputs);
        }


        [Fact]
        public void CreateEmailTypes_ScheduleAnnouncement_SubjectContainsSchedulePlaceholder()
        {
            // Arrange

            EmailType schedule =
                GetEmailType(
                    "Schedule Announcement");

            EmailDetailsInputs details =
                schedule.inputs
                    .OfType<EmailDetailsInputs>()
                    .Single();


            // Assert

            Assert.Contains(
                "[SCHEDULE NAME]",
                details.Subject);
        }


        // =========================================================
        // NEW INSTANCES
        // =========================================================

        [Fact]
        public void CreateEmailTypes_CalledTwice_ReturnsDifferentLists()
        {
            // Act

            List<EmailType> first =
                EmailTypeService
                    .CreateEmailTypes();

            List<EmailType> second =
                EmailTypeService
                    .CreateEmailTypes();


            // Assert

            Assert.NotSame(
                first,
                second);
        }


        [Fact]
        public void CreateEmailTypes_CalledTwice_EmailTypesAreDifferentInstances()
        {
            // Act

            List<EmailType> first =
                EmailTypeService
                    .CreateEmailTypes();

            List<EmailType> second =
                EmailTypeService
                    .CreateEmailTypes();


            // Assert

            Assert.NotSame(
                first[0],
                second[0]);
        }


        // =========================================================
        // HELPERS
        // =========================================================

        private static EmailType GetEmailType(
            string displayName)
        {
            return EmailTypeService
                .CreateEmailTypes()
                .Single(
                    emailType =>
                        emailType.displayName ==
                        displayName);
        }
    }
}
