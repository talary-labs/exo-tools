using Exo.Platform.State;
using Microsoft.Extensions.Logging.Abstractions;

namespace Exo.Platform.UnitTests.State;

public sealed class JsonFileStoreShould : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "exo-tests", Guid.NewGuid().ToString("N")[..8]);

    private JsonFileStore<TestState> Store(int version = 1) =>
        new(Path.Combine(folder, "state.json"), version, () => new TestState(), NullLogger.Instance);

    [Fact]
    public void LoadWhatWasSaved()
    {
        Store().Save(new TestState { Version = 1, Name = "kept" });

        Store().Load().Name.ShouldBe("kept");
    }

    [Fact]
    public void SetAnUnreadableFileAsideAndStartEmpty()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "state.json"), "{ not json");

        Store().Load().Name.ShouldBeNull();
        Directory.GetFiles(folder, "state.corrupt-*.json").ShouldHaveSingleItem();
    }

    [Fact]
    public void RefuseAFileFromANewerVersion()
    {
        Store(2).Save(new TestState { Version = 2 });

        Should.Throw<ExoException>(() => Store(1).Load());
    }

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    public sealed class TestState : IVersionedState
    {
        public int Version { get; set; }

        public string? Name { get; set; }
    }
}
