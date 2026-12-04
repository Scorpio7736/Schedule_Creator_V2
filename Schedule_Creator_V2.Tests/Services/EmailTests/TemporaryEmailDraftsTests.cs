using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using Schedule_Creator_V2.Services.Email;

namespace Schedule_Creator_V2.Tests.Services.Email;

public sealed class TemporaryEmailDraftsTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"scv2-drafts-test-{Guid.NewGuid():N}");

    [Fact]
    public void HandoffWritesUnsentContentAndCleansUpOnlyExpiredManagedFiles()
    {
        const string content = "X-Unsent: 1\r\nSubject: Synthetic test\r\n";
        string first = TemporaryEmailDrafts.SaveAndOpen(directory, content, path =>
            Assert.Equal(content, File.ReadAllText(path)));
        string second = TemporaryEmailDrafts.SaveAndOpen(directory, content, _ => { });
        Assert.Matches(@"^Draft_[0-9a-f]{32}\.eml$", Path.GetFileName(first));
        var security = new DirectoryInfo(directory).GetAccessControl();
        Assert.True(security.AreAccessRulesProtected);
        var rule = Assert.IsType<FileSystemAccessRule>(
            Assert.Single(security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<AuthorizationRule>()));
        using var identity = WindowsIdentity.GetCurrent();
        Assert.Equal(identity.User, rule.IdentityReference);
        string export = Path.Combine(directory, "deliberate-export.eml");
        File.WriteAllText(export, content);
        DateTime now = DateTime.UtcNow;
        File.SetLastWriteTimeUtc(first, now.AddHours(-25));
        File.SetLastWriteTimeUtc(export, now.AddHours(-25));

        TemporaryEmailDrafts.CleanupExpired(directory, now);

        Assert.False(File.Exists(first));
        Assert.True(File.Exists(second));
        Assert.True(File.Exists(export));
    }

    [Fact]
    public void FailedHandoffRemovesItsTemporaryDraft()
    {
        string? draftPath = null;
        Assert.Throws<InvalidOperationException>(() =>
            TemporaryEmailDrafts.SaveAndOpen(directory, "Synthetic draft", path =>
            {
                draftPath = path;
                Assert.True(File.Exists(path));
                throw new InvalidOperationException("Test handoff failure");
            }));

        Assert.NotNull(draftPath);
        Assert.False(File.Exists(draftPath));
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            foreach (string path in Directory.EnumerateFiles(directory))
            {
                File.Delete(path);
            }
            Directory.Delete(directory);
        }
    }
}
