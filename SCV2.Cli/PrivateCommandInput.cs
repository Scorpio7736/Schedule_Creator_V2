using System.Text.Json;

namespace SCV2.Cli;

internal static class PrivateCommandInput
{
    private const int MaximumBytes = 16 * 1024 * 1024;
    private const string InputOption = "--input-json";

    internal static async Task<int> RunAsync(string[] args, Func<string[], Task<int>> runCommand)
    {
        int prefixLength = args switch
        {
            ["email", ("draft" or "send" or "mass"), _, InputOption, ..] => 3,
            ["open", "send-email", _, InputOption, ..] => 3,
            ["open", ("add-staff" or "edit-staff" or "remove-staff" or "add-days-off" or "remove-days-off"
                or "add-availability" or "add-belay-certification"), InputOption, ..] => 2,
            ["staff", ("add" or "edit" or "remove"), InputOption, ..] => 2,
            ["time-off", ("add" or "remove"), InputOption, ..] => 2,
            ["availability", ("add-fresh" or "add-to" or "reset"), InputOption, ..] => 2,
            ["belay", ("set" or "remove"), InputOption, ..] => 2,
            _ => 0
        };
        if (prefixLength == 0)
        {
            return await runCommand(args);
        }

        bool requiresConfirmation = args[0] is "staff" or "time-off" or "availability" or "belay";
        if (args.Length < prefixLength + 2 || string.IsNullOrWhiteSpace(args[prefixLength + 1]))
        {
            Console.Error.WriteLine("Provide --input-json - for redirected standard input or specify a local JSON file.");
            return 2;
        }

        string[] trailing = args[(prefixLength + 2)..];
        if (requiresConfirmation)
        {
            if (trailing is ["--n"])
            {
                Console.Error.WriteLine("Cancelled. No changes were saved.");
                return 1;
            }

            if (trailing is not ["--y"])
            {
                Console.Error.WriteLine("Private database writes require --y after approval.");
                return 2;
            }
        }
        else if (trailing.Length != 0)
        {
            Console.Error.WriteLine("Put the command options inside the private JSON arguments array.");
            return 2;
        }

        string source = args[prefixLength + 1];
        if (source == "-" && !Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Redirect standard input or specify a local JSON file.");
            return 2;
        }

        string[] privateArguments;
        try
        {
            using Stream input = source == "-" ? Console.OpenStandardInput() : OpenLocalFile(source);
            privateArguments = await ReadArgumentsAsync(input);
        }
        catch (Exception exception) when (exception is JsonException or IOException or InvalidDataException
            or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            Console.Error.WriteLine("Could not read private input. Provide a UTF-8 JSON object with one arguments array of strings, up to 16 MiB.");
            return 2;
        }

        // Legacy handlers include command details in their output. Keep private-mode output generic.
        TextWriter output = Console.Out;
        TextWriter errors = Console.Error;
        int result;
        try
        {
            Console.SetOut(TextWriter.Null);
            Console.SetError(TextWriter.Null);
            result = await runCommand([.. args[..prefixLength], .. privateArguments, .. trailing]);
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or AccessViolationException))
        {
            result = 1;
        }
        finally
        {
            Console.SetOut(output);
            Console.SetError(errors);
        }

        if (result == 0)
        {
            output.WriteLine("SCV2 completed the private-input command.");
        }
        else
        {
            errors.WriteLine(result == 2
                ? "SCV2 rejected the private command options. Check the command syntax and required fields."
                : "SCV2 could not complete the private-input command. Check the outcome before retrying.");
        }
        return result;
    }

    private static FileStream OpenLocalFile(string source)
    {
        string path = Path.GetFullPath(source);
        string root = Path.GetPathRoot(path)!;
        if (path.StartsWith(@"\\", StringComparison.Ordinal) ||
            new DriveInfo(root).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram or DriveType.CDRom))
        {
            throw new ArgumentException("Use a local file.");
        }

        string current = root;
        foreach (string part in path[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw new ArgumentException("Use a file without linked or redirected path components.");
            }
        }
        return File.OpenRead(path);
    }

    internal static async Task<string[]> ReadArgumentsAsync(Stream input)
    {
        using var bytes = new MemoryStream();
        var buffer = new byte[8192];
        int count;
        while ((count = await input.ReadAsync(buffer)) != 0)
        {
            if (bytes.Length + count > MaximumBytes)
            {
                throw new InvalidDataException("Private input is too large.");
            }
            bytes.Write(buffer, 0, count);
        }

        ReadOnlyMemory<byte> json = bytes.GetBuffer().AsMemory(0, (int)bytes.Length);
        if (json.Span.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
        {
            json = json[3..];
        }
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Expected a JSON object.");
        }
        var properties = document.RootElement.EnumerateObject();
        if (!properties.MoveNext() || properties.Current.Name != "arguments" ||
            properties.Current.Value.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Expected an arguments array.");
        }
        JsonElement arguments = properties.Current.Value;
        if (properties.MoveNext())
        {
            throw new JsonException("Only the arguments property is supported.");
        }

        var result = new string[arguments.GetArrayLength()];
        int index = 0;
        foreach (JsonElement argument in arguments.EnumerateArray())
        {
            if (argument.ValueKind != JsonValueKind.String ||
                argument.GetString() is not { } value ||
                value is "--y" or "--n" or InputOption ||
                value.Contains('\0'))
            {
                throw new JsonException("Invalid private command argument.");
            }
            result[index++] = value;
        }
        return result;
    }
}
