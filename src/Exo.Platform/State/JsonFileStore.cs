using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace Exo.Platform.State;

/// <summary>Saved tool state, versioned so an older tool refuses a file a newer one wrote.</summary>
public interface IVersionedState
{
    int Version { get; set; }
}

/// <summary>
/// Keeps one piece of tool state in a JSON file on the engineer's machine, so a new session picks it up.
/// A crash leaves either the old file or the new one, never half a file.
/// </summary>
public sealed class JsonFileStore<TState>(string filePath, int currentVersion, Func<TState> empty, ILogger logger, TimeProvider? time = null)
    where TState : class, IVersionedState
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public string FilePath { get; } = filePath;

    /// <summary>
    /// The saved state, or an empty state when none is saved. An unreadable file is set aside; a file from a newer
    /// version, or one that cannot be set aside, fails the load and is left alone.
    /// </summary>
    public TState Load()
    {
        if (!File.Exists(FilePath))
        {
            return empty();
        }

        try
        {
            var json = File.ReadAllText(FilePath);
            using var document = JsonDocument.Parse(json);
            var version = document.RootElement.TryGetProperty("version", out var value) && value.ValueKind == JsonValueKind.Number
                ? value.GetInt32()
                : 1;
            if (version > currentVersion)
            {
                throw new ExoException($"{FilePath} was saved by a newer version of the tool. Update the tool.");
            }

            var state = JsonSerializer.Deserialize<TState>(json, JsonOptions) ?? throw new JsonException("Empty state.");
            state.Version = currentVersion;
            return state;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            var stamp = (time ?? TimeProvider.System).GetUtcNow().ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var corruptPath = Path.Combine(
                Path.GetDirectoryName(FilePath)!, $"{Path.GetFileNameWithoutExtension(FilePath)}.corrupt-{stamp}.json");
            try
            {
                File.Move(FilePath, corruptPath, overwrite: true);
            }
            catch (Exception moveException) when (moveException is IOException or UnauthorizedAccessException)
            {
                // Starting empty would overwrite the file on the next save, so the load fails and the file stays.
                throw new ExoException($"The state {FilePath} is unreadable and could not be set aside: {moveException.Message}");
            }

            logger.LogWarning(exception, "State {Path} is unreadable; moved it to {CorruptPath} and started empty", FilePath, corruptPath);
            return empty();
        }
    }

    public void Save(TState state) => AtomicFile.Write(FilePath, JsonSerializer.Serialize(state, JsonOptions));
}
