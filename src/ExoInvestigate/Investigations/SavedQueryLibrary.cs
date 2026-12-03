using Microsoft.Extensions.Logging;

namespace ExoInvestigate.Investigations;

public sealed class SavedQueryFile : IVersionedState
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public List<SavedQuery> Queries { get; init; } = [];
}

/// <summary>
/// The saved queries every session shares, in the tool's folder. Each change reads the file again first, so a query
/// another session saved meanwhile is kept.
/// </summary>
public sealed class SavedQueryLibrary(string toolFolder, ILogger logger, TimeProvider time)
{
    private static readonly Lock Gate = new();
    private readonly JsonFileStore<SavedQueryFile> store = new(Path.Combine(toolFolder, "saved-queries.json"), SavedQueryFile.CurrentVersion, () => new SavedQueryFile(), logger, time);

    public IReadOnlyList<SavedQuery> All()
    {
        lock (Gate)
        {
            return store.Load().Queries;
        }
    }

    public T Change<T>(Func<List<SavedQuery>, T> change)
    {
        lock (Gate)
        {
            var file = store.Load();
            var result = change(file.Queries);
            store.Save(file);
            return result;
        }
    }

    /// <summary>Takes in queries saved before the library had its own file, once, when the file does not exist yet.</summary>
    public void Seed(IEnumerable<SavedQuery> earlier)
    {
        lock (Gate)
        {
            if (!File.Exists(store.FilePath) && earlier.ToList() is { Count: > 0 } queries)
            {
                store.Save(new SavedQueryFile { Queries = queries });
            }
        }
    }
}
