using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace Schedule_Creator_V2.Services.Email;

internal static class TemporaryEmailDrafts
{
    private const string FilePrefix = "Draft_";
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    private static string DirectoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Schedule_Creator_V2.TempDrafts");

    internal static string SaveAndOpen(string content, Action<string> open) =>
        SaveAndOpen(DirectoryPath, content, open);

    internal static string SaveAndOpen(string directory, string content, Action<string> open)
    {
        string path = Path.Combine(PrepareDirectory(directory).FullName, $"{FilePrefix}{Guid.NewGuid():N}.eml");
        CleanupExpired(directory, DateTime.UtcNow);
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            try
            {
                using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true);
                writer.Write(content);
            }
            catch
            {
                stream.Dispose();
                TryDelete(path);
                throw;
            }
        }

        try
        {
            open(path);
            return path;
        }
        catch
        {
            TryDelete(path);
            throw;
        }
    }

    internal static void CleanupExpired() => CleanupExpired(DirectoryPath, DateTime.UtcNow);

    internal static void CleanupExpired(string directory, DateTime utcNow)
    {
        try
        {
            if (!Directory.Exists(directory) ||
                (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
            {
                return;
            }

            foreach (string path in Directory.EnumerateFiles(directory, $"{FilePrefix}*.eml"))
            {
                if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(path)[FilePrefix.Length..], "N", out _) &&
                    (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0 &&
                    File.GetLastWriteTimeUtc(path) <= utcNow - Lifetime)
                {
                    TryDelete(path);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Retry inaccessible files during a later cleanup pass.
        }
    }

    private static DirectoryInfo PrepareDirectory(string directoryPath)
    {
        using var identity = WindowsIdentity.GetCurrent();
        SecurityIdentifier user = identity.User
            ?? throw new InvalidOperationException("Could not identify the Windows user for temporary drafts.");
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow));

        var directory = new DirectoryInfo(directoryPath);
        directory.Create(security);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidOperationException("The temporary draft directory must not be a redirected path.");
        }

        directory.SetAccessControl(security);
        return directory;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A mail client may still hold the file. A later pass can retry.
        }
    }
}
