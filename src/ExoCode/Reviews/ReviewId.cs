using System.Security.Cryptography;
using System.Text;

namespace ExoCode.Reviews;

public static class ReviewId
{
    /// <summary>The stable id of a review of <paramref name="branch"/> in the repo at <paramref name="repoRoot"/>.</summary>
    public static string For(string repoRoot, string branch) => For(repoRoot, branch, OperatingSystem.IsWindows());

    internal static string For(string repoRoot, string branch, bool caseInsensitivePaths)
    {
        var root = repoRoot.Replace('\\', '/').TrimEnd('/');
        if (caseInsensitivePaths)
        {
            root = root.ToLowerInvariant();
        }

        var hash = SHA1.HashData(Encoding.UTF8.GetBytes($"{root}|{branch}"));
        return Convert.ToHexStringLower(hash)[..12];
    }
}
