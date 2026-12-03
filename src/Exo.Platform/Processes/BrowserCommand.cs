using System.Diagnostics;
using System.Text;

namespace Exo.Platform.Processes;

/// <summary>
/// Turns the <c>BROWSER</c> environment variable into the process that opens an address. Only the first of several
/// commands separated by the path separator is used.
/// </summary>
public static class BrowserCommand
{
    public const string Variable = "BROWSER";

    private const string AddressPlaceholder = "%s";

    /// <summary>
    /// The process <paramref name="browser"/> asks for to open <paramref name="address"/>, or null when it is unset or blank.
    /// The address replaces each <c>%s</c>, or is the last argument when there is none.
    /// </summary>
    public static ProcessStartInfo? FromVariable(string? browser, Uri address, bool isWindows, Func<string, bool> fileExists)
    {
        var command = browser?.Split(isWindows ? ';' : ':')[0].Trim();
        if (string.IsNullOrEmpty(command))
        {
            return null;
        }

        // An unquoted path with spaces, such as C:\Users\First Last\sesh-open.cmd, is one program, not several words.
        var unquoted = command.Trim('"');
        var words = fileExists(unquoted) ? [unquoted] : Split(command, isWindows);
        if (words.Count == 0)
        {
            return null;
        }

        var url = address.AbsoluteUri;
        var arguments = words.Skip(1).ToList();
        if (arguments.Any(word => word.Contains(AddressPlaceholder, StringComparison.Ordinal)))
        {
            arguments = [.. arguments.Select(word => word.Replace(AddressPlaceholder, url, StringComparison.Ordinal))];
        }
        else
        {
            arguments.Add(url);
        }

        var program = words[0];
        return isWindows && IsBatchFile(program)
            ? ThroughCmd(program, arguments)
            : WithArguments(program, arguments);
    }

    private static bool IsBatchFile(string program) =>
        program.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) || program.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Runs a batch file through cmd.exe, every word quoted so characters such as &amp; in the address stay literal.
    /// The whole line is quoted again because /s strips the outer pair.
    /// </summary>
    private static ProcessStartInfo ThroughCmd(string program, IEnumerable<string> arguments)
    {
        var line = string.Join(' ', new[] { program }.Concat(arguments).Select(word => $"\"{word}\""));
        return new ProcessStartInfo("cmd.exe", $"/d /s /c \"{line}\"") { CreateNoWindow = true };
    }

    private static ProcessStartInfo WithArguments(string program, IEnumerable<string> arguments) =>
        new(program, arguments) { CreateNoWindow = true };

    /// <summary>Splits a command into words at spaces outside quotes; single quotes count only outside Windows.</summary>
    private static List<string> Split(string command, bool isWindows)
    {
        List<string> words = [];
        var word = new StringBuilder();
        var inWord = false;
        char? quote = null;
        foreach (var character in command)
        {
            if (quote is not null)
            {
                if (character == quote)
                {
                    quote = null;
                }
                else
                {
                    word.Append(character);
                }
            }
            else if (character == '"' || (character == '\'' && !isWindows))
            {
                quote = character;
                inWord = true;
            }
            else if (char.IsWhiteSpace(character))
            {
                if (inWord)
                {
                    words.Add(word.ToString());
                    word.Clear();
                    inWord = false;
                }
            }
            else
            {
                word.Append(character);
                inWord = true;
            }
        }

        if (inWord)
        {
            words.Add(word.ToString());
        }

        return words;
    }
}
