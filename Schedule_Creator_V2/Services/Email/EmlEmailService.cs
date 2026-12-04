using Schedule_Creator_V2.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;

namespace Schedule_Creator_V2.Services.Email
{
    public static class EmlEmailService
    {
        public static string CreateAndOpenEmail(
    IEnumerable<Staff> toStaffMembers,
    IEnumerable<Staff> ccStaffMembers,
    string subject,
    string htmlBody)
        {
            string emlContent = BuildDraftContent(toStaffMembers, ccStaffMembers, subject, htmlBody);
            return TemporaryEmailDrafts.SaveAndOpen(emlContent, OpenEmlFile);
        }

        internal static void SaveNewDraft(string path, IEnumerable<Staff> toStaffMembers,
            IEnumerable<Staff> ccStaffMembers, string subject, string htmlBody)
        {
            string content = BuildDraftContent(toStaffMembers, ccStaffMembers, subject, htmlBody);
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.Write(content);
        }

        internal static string BuildDraftContent(IEnumerable<Staff> toStaffMembers,
            IEnumerable<Staff> ccStaffMembers, string subject, string htmlBody) =>
            BuildMessageContent(toStaffMembers, ccStaffMembers, subject, htmlBody, unsent: true);

        internal static string BuildMessageContent(IEnumerable<Staff> toStaffMembers,
            IEnumerable<Staff> ccStaffMembers, string subject, string htmlBody, bool unsent)
        {
            ArgumentNullException.ThrowIfNull(
                toStaffMembers);

            ArgumentNullException.ThrowIfNull(
                ccStaffMembers);

            List<string> toAddresses =
                GetRecipientAddresses(
                    toStaffMembers);

            if (toAddresses.Count == 0)
            {
                throw new InvalidOperationException(
                    "No valid To recipient email addresses were found.");
            }

            List<string> ccAddresses =
                GetRecipientAddresses(
                    ccStaffMembers)
                    .Where(ccAddress =>
                        !toAddresses.Contains(
                            ccAddress,
                            StringComparer.OrdinalIgnoreCase))
                    .ToList();

            return BuildEmlContent(toAddresses, ccAddresses, subject, htmlBody, unsent);
        }

        private static string BuildEmlContent(
    List<string> toAddresses,
    List<string> ccAddresses,
    string subject,
    string htmlBody,
    bool unsent)
        {
            string boundary =
                "ScheduleCreatorBoundary_" +
                Guid.NewGuid().ToString("N");

            string encodedSubject =
                EncodeHeaderValue(subject);

            string plainTextBody =
                ConvertHtmlToPlainText(htmlBody);

            string encodedPlainText =
                ConvertToBase64WithLineBreaks(
                    plainTextBody);

            string encodedHtml =
                ConvertToBase64WithLineBreaks(
                    htmlBody);

            StringBuilder emlBuilder =
                new StringBuilder();

            /*
             * X-Unsent must be placed before the other headers.
             * Outlook uses this to identify the file as an unsent message.
             */
            if (unsent)
            {
                emlBuilder.Append("X-Unsent: 1\r\n");
            }

            /*
             * Primary recipients.
             */
            emlBuilder.Append(
                "To: ");

            emlBuilder.Append(
                string.Join(
                    ", ",
                    toAddresses));

            emlBuilder.Append(
                "\r\n");

            /*
             * Carbon-copy recipients.
             * Do not write the header when no CC recipients were selected.
             */
            if (ccAddresses.Count > 0)
            {
                emlBuilder.Append(
                    "Cc: ");

                emlBuilder.Append(
                    string.Join(
                        ", ",
                        ccAddresses));

                emlBuilder.Append(
                    "\r\n");
            }

            emlBuilder.Append(
                "Subject: ");

            emlBuilder.Append(
                encodedSubject);

            emlBuilder.Append(
                "\r\n");

            emlBuilder.Append(
                "Date: ");

            emlBuilder.Append(
                DateTimeOffset.Now.ToString("r"));

            emlBuilder.Append(
                "\r\n");

            emlBuilder.Append(
                "MIME-Version: 1.0\r\n");

            emlBuilder.Append(
                "Content-Type: multipart/alternative; ");

            emlBuilder.Append(
                $"boundary=\"{boundary}\"\r\n");

            emlBuilder.Append(
                "\r\n");

            /*
             * Plain-text fallback.
             */
            emlBuilder.Append(
                $"--{boundary}\r\n");

            emlBuilder.Append(
                "Content-Type: text/plain; charset=\"utf-8\"\r\n");

            emlBuilder.Append(
                "Content-Transfer-Encoding: base64\r\n");

            emlBuilder.Append(
                "\r\n");

            emlBuilder.Append(
                encodedPlainText);

            emlBuilder.Append(
                "\r\n");

            /*
             * Full HTML email body.
             */
            emlBuilder.Append(
                $"--{boundary}\r\n");

            emlBuilder.Append(
                "Content-Type: text/html; charset=\"utf-8\"\r\n");

            emlBuilder.Append(
                "Content-Transfer-Encoding: base64\r\n");

            emlBuilder.Append(
                "\r\n");

            emlBuilder.Append(
                encodedHtml);

            emlBuilder.Append(
                "\r\n");

            /*
             * Close the MIME boundary.
             */
            emlBuilder.Append(
                $"--{boundary}--\r\n");

            return emlBuilder.ToString();
        }

        private static List<string> GetRecipientAddresses(
            IEnumerable<Staff> staffMembers)
        {
            List<string> validAddresses =
                new List<string>();

            List<string> invalidStaffMembers =
                new List<string>();

            foreach (Staff staffMember in staffMembers)
            {
                string emailAddress =
                    staffMember.email?.Trim()
                    ?? string.Empty;

                if (!IsValidEmailAddress(emailAddress))
                {
                    string displayName =
                        string.IsNullOrWhiteSpace(
                            staffMember.displayName)
                            ? "Unknown staff member"
                            : staffMember.displayName;

                    invalidStaffMembers.Add(
                        displayName);

                    continue;
                }

                validAddresses.Add(
                    emailAddress);
            }

            if (invalidStaffMembers.Count > 0)
            {
                throw new InvalidOperationException(
                    "The following selected staff members do not " +
                    "have valid email addresses:\n\n" +
                    string.Join(
                        Environment.NewLine,
                        invalidStaffMembers));
            }

            return validAddresses
                .Distinct(
                    StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static bool IsValidEmailAddress(
            string emailAddress)
        {
            if (string.IsNullOrWhiteSpace(emailAddress))
            {
                return false;
            }

            try
            {
                MailAddress parsedAddress =
                    new MailAddress(emailAddress);

                return string.Equals(
                    parsedAddress.Address,
                    emailAddress,
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static void OpenEmlFile(
            string emlFilePath)
        {
            try
            {
                using var process = Process.Start(
                    new ProcessStartInfo
                    {
                        FileName = emlFilePath,
                        UseShellExecute = true
                    });
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    "The generated email file could not be opened.\n\n" +
                    "Make sure Outlook (new) is assigned as the " +
                    "default application for .eml files.",
                    exception);
            }
        }

        private static string EncodeHeaderValue(
            string value)
        {
            string safeValue =
                value ?? string.Empty;

            byte[] valueBytes =
                Encoding.UTF8.GetBytes(
                    safeValue);

            string base64Value =
                Convert.ToBase64String(
                    valueBytes);

            return $"=?utf-8?B?{base64Value}?=";
        }

        private static string ConvertToBase64WithLineBreaks(
            string value)
        {
            byte[] contentBytes =
                Encoding.UTF8.GetBytes(
                    value ?? string.Empty);

            return Convert.ToBase64String(
                contentBytes,
                Base64FormattingOptions.InsertLineBreaks);
        }

        private static string ConvertHtmlToPlainText(
            string html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return string.Empty;
            }

            string text =
                Regex.Replace(
                    html,
                    @"<\s*br\s*/?\s*>",
                    Environment.NewLine,
                    RegexOptions.IgnoreCase);

            text =
                Regex.Replace(
                    text,
                    @"</\s*p\s*>",
                    Environment.NewLine +
                    Environment.NewLine,
                    RegexOptions.IgnoreCase);

            text =
                Regex.Replace(
                    text,
                    @"</\s*div\s*>",
                    Environment.NewLine,
                    RegexOptions.IgnoreCase);

            text =
                Regex.Replace(
                    text,
                    @"<style\b[^>]*>.*?</style>",
                    string.Empty,
                    RegexOptions.IgnoreCase |
                    RegexOptions.Singleline);

            text =
                Regex.Replace(
                    text,
                    @"<script\b[^>]*>.*?</script>",
                    string.Empty,
                    RegexOptions.IgnoreCase |
                    RegexOptions.Singleline);

            text =
                Regex.Replace(
                    text,
                    @"<[^>]+>",
                    string.Empty,
                    RegexOptions.Singleline);

            text =
                WebUtility.HtmlDecode(text);

            text =
                Regex.Replace(
                    text,
                    @"[ \t]+\r?\n",
                    Environment.NewLine);

            text =
                Regex.Replace(
                    text,
                    @"(\r?\n){3,}",
                    Environment.NewLine +
                    Environment.NewLine);

            return text.Trim();
        }
    }
}
