using Exo.Platform.State;

namespace Exo.Platform.UnitTests.State;

public sealed class SessionFoldersShould : IDisposable
{
    private readonly string tool = Path.Combine(Path.GetTempPath(), "exo-tests", Guid.NewGuid().ToString("N")[..8]);

    [Fact]
    public void GiveEachSessionItsOwnFolder_AndTheToolFolderWithoutOne()
    {
        SessionFolders.For(tool, "35d54327-cc3b").ShouldBe(Path.Combine(tool, "sessions", "35d54327-cc3b"));
        SessionFolders.For(tool, null).ShouldBe(tool);
    }

    [Fact]
    public void ListOtherSessionsWithState_AndTheSharedFolder_NewestFirst()
    {
        var current = SessionFolders.For(tool, "now");
        Saved(SessionFolders.For(tool, "older"), DateTime.UtcNow.AddDays(-2));
        Saved(SessionFolders.For(tool, "newer"), DateTime.UtcNow.AddHours(-1));
        Saved(tool, DateTime.UtcNow.AddDays(-5));
        Saved(current, DateTime.UtcNow);
        Directory.CreateDirectory(SessionFolders.For(tool, "empty"));

        SessionFolders.Earlier(tool, current).Select(s => s.Id).ShouldBe(["newer", "older", SessionFolders.SharedId]);
    }

    [Fact]
    public void PruneOldSessions_ButKeepTheSharedFolder()
    {
        var current = SessionFolders.For(tool, "now");
        Saved(SessionFolders.For(tool, "old"), DateTime.UtcNow.AddDays(-40));
        Saved(SessionFolders.For(tool, "recent"), DateTime.UtcNow.AddDays(-3));
        Saved(tool, DateTime.UtcNow.AddDays(-40));

        SessionFolders.Prune(tool, current, TimeSpan.FromDays(30), DateTime.UtcNow);

        SessionFolders.Earlier(tool, current).Select(s => s.Id).ShouldBe(["recent", SessionFolders.SharedId]);
    }

    public void Dispose()
    {
        if (Directory.Exists(tool))
        {
            Directory.Delete(tool, recursive: true);
        }
    }

    private static void Saved(string folder, DateTime at)
    {
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "state.json");
        File.WriteAllText(file, "{}");
        File.SetLastWriteTimeUtc(file, at);
    }
}
