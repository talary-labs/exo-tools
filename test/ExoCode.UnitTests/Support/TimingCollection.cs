namespace ExoCode.UnitTests.Support;

/// <summary>Tests that measure how fast something happens run alone, after the others, so a busy machine does not fail them.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingCollection
{
    public const string Name = "Timing";
}
