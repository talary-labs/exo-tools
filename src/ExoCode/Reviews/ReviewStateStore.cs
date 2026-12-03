using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace ExoCode.Reviews;

/// <summary>Keeps a review's state in a file inside the repo's git folder.</summary>
public sealed partial class ReviewStateStore(string gitDir, string branch, ILogger logger, TimeProvider? time = null)
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The names the tool had before ExoCode, newest first; their folder and thread source are taken over on first use.</summary>
    internal static readonly IReadOnlyList<string> LegacyNames = ["exobranch", "premerge"];

    public string FilePath { get; } = Path.Combine(FolderFor(gitDir), $"{Slug(branch)}.json");

    /// <summary>The folder in <paramref name="gitDir"/> that holds review files, moved from its legacy name if needed.</summary>
    public static string FolderFor(string gitDir)
    {
        var folder = Path.Combine(gitDir, "exocode");
        var legacy = LegacyNames.Select(name => Path.Combine(gitDir, name)).FirstOrDefault(Directory.Exists);
        if (!Directory.Exists(folder) && legacy is not null)
        {
            try
            {
                Directory.Move(legacy, folder);
            }
            catch (IOException)
            {
                // Another process moved it first, or a file in it is open; either way the new folder is used from here on.
            }
        }

        return folder;
    }

    /// <summary>
    /// The saved state upgraded to the current version, or an empty state when none is saved. An unreadable file is
    /// set aside; a file from a newer version, or one that cannot be read or set aside, fails the load and is left alone.
    /// </summary>
    public ReviewState Load()
    {
        if (!File.Exists(FilePath))
        {
            return ReviewState.Empty(branch);
        }

        try
        {
            var json = File.ReadAllText(FilePath);
            using var document = JsonDocument.Parse(json);
            var version = document.RootElement.TryGetProperty("version", out var value) && value.ValueKind == JsonValueKind.Number
                ? value.GetInt32()
                : 1;

            if (version > ReviewState.CurrentVersion)
            {
                throw new ExoCodeException("This review was saved by a newer ExoCode. Update the tool.");
            }

            var state = JsonSerializer.Deserialize<ReviewState>(json, JsonOptions) ?? throw new JsonException("Empty state.");
            state.Version = ReviewState.CurrentVersion;
            state.Branch = string.IsNullOrEmpty(state.Branch) ? branch : state.Branch;
            state.Viewed ??= [];
            state.Threads ??= [];
            state.Batches ??= [];
            state.Dismissed ??= [];
            foreach (var thread in state.Threads.Where(thread => LegacyNames.Contains(thread.Source)))
            {
                thread.Source = ReviewThread.ExoCodeSource;
            }

            return state;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            var stamp = (time ?? TimeProvider.System).GetUtcNow().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var corruptPath = Path.Combine(Path.GetDirectoryName(FilePath)!, $"{Slug(branch)}.corrupt-{stamp}.json");
            try
            {
                File.Move(FilePath, corruptPath, overwrite: true);
            }
            catch (Exception moveException) when (moveException is IOException or UnauthorizedAccessException)
            {
                // Starting empty would overwrite the file on the next save, so the load fails and the file stays.
                throw new ExoCodeException($"The review state {FilePath} is unreadable and could not be set aside: {moveException.Message}");
            }

            logger.LogWarning(exception, "Review state {Path} is unreadable; moved it to {CorruptPath} and started empty", FilePath, corruptPath);
            return ReviewState.Empty(branch);
        }
    }

    /// <summary>Saves the state so that a crash leaves either the old file or the new one, never half a file.</summary>
    public void Save(ReviewState state) =>
        AtomicFile.Write(FilePath, JsonSerializer.Serialize(state, JsonOptions));

    public static string Slug(string branch) => UnsafeCharacters().Replace(branch, "-");

    [GeneratedRegex("[^A-Za-z0-9._-]")]
    private static partial Regex UnsafeCharacters();
}
