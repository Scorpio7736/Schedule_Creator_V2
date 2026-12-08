using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace SCV2.Cli.Tests;

public sealed class PrivateCommandInputTests
{
    [Fact]
    public async Task StdinExportsUnsentDraftWithoutEchoingPrivateFields()
    {
        using var directory = new TestDirectory();
        const string address = "synthetic-recipient@example.invalid";
        const string body = "Café \"quoted\" text\nSecond line";
        string json = JsonSerializer.Serialize(new
        {
            arguments = new[] { "--recipient", address, "Sample", "--subject", "Synthetic subject",
                "--body", body, "--out-dir", directory.Path }
        });

        var result = await RunAsync(["email", "mass", "custom", "--input-json", "-"], json);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("SCV2 completed the private-input command.", result.Output.Trim());
        Assert.Empty(result.Error);
        string draft = await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(directory.Path, "*.eml")));
        Assert.Contains($"To: {address}", draft);
        Assert.Contains("X-Unsent: 1", draft);
        string transferEncoding = "Content-Transfer-Encoding: base64\r\n\r\n";
        int plainTextStart = draft.IndexOf(transferEncoding, StringComparison.Ordinal) + transferEncoding.Length;
        int plainTextEnd = draft.IndexOf("\r\n--", plainTextStart, StringComparison.Ordinal);
        string plainText = Encoding.UTF8.GetString(Convert.FromBase64String(draft[plainTextStart..plainTextEnd]));
        Assert.Contains("Café \"quoted\" text", plainText);
        Assert.Contains("Second line", plainText);
    }

    [Fact]
    public async Task FileInputSuppressesErrorsThatWouldExposeArguments()
    {
        using var directory = new TestDirectory();
        string path = Path.Combine(directory.Path, "private-input.json");
        await File.WriteAllTextAsync(path, """{"arguments":["--synthetic-confidential-value"]}""");

        var result = await RunAsync(["email", "draft", "custom", "--input-json", path]);

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains("rejected the private command options", result.Error);
        Assert.DoesNotContain("synthetic-confidential-value", result.Error);
    }

    [Theory]
    [InlineData("""{"arguments":["--first-name","Synthetic name"]}""", false, "require --y")]
    [InlineData("""{"arguments":["--first-name","Synthetic name","--y"]}""", true, "Could not read private input")]
    [InlineData("""{"arguments":["--first-name",null]}""", true, "Could not read private input")]
    public async Task DatabaseWriteRequiresApprovalOutsideValidJson(string json, bool approved, string error)
    {
        string[] command = ["staff", "add", "--input-json", "-"];
        var result = await RunAsync(approved ? [.. command, "--y"] : command, json);

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains(error, result.Error);
        Assert.DoesNotContain("Synthetic name", result.Error);
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(string[] args, string? input = null)
    {
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "SCV2.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string argument in args)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        if (input is not null)
        {
            await process.StandardInput.WriteAsync(input);
        }
        process.StandardInput.Close();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
        return (process.ExitCode, await output, await error);
    }

    private sealed class TestDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("scv2-private-input-").FullName;

        public void Dispose()
        {
            foreach (string file in Directory.EnumerateFiles(Path))
            {
                File.Delete(file);
            }
            Directory.Delete(Path);
        }
    }
}
