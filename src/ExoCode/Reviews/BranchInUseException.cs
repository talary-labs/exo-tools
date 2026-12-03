namespace ExoCode.Reviews;

/// <summary>Another running ExoCode session has a review of the branch open.</summary>
public sealed class BranchInUseException(string branch, DateTime since)
    : ExoCodeException($"Branch '{branch}' is open in another ExoCode session (started {since.ToLocalTime():yyyy-MM-dd HH:mm}).")
{
    public string Branch { get; } = branch;
}
