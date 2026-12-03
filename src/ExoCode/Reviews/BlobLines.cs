using System.Text;
using ExoCode.Git;

namespace ExoCode.Reviews;

/// <summary>A blob's text as numbered lines, without line endings.</summary>
public sealed class BlobLines(IReadOnlyList<string> lines)
{
    public int Count => lines.Count;

    public static async Task<BlobLines> ReadAsync(GitReader git, string root, string blob, CancellationToken cancellationToken) =>
        Parse(await git.ReadBlobAsync(root, blob, cancellationToken));

    public static BlobLines Parse(byte[] bytes)
    {
        var span = bytes.AsSpan();
        var text = Encoding.UTF8.GetString(span.StartsWith(Encoding.UTF8.Preamble) ? span[Encoding.UTF8.Preamble.Length..] : span);
        if (text.Length == 0)
        {
            return new BlobLines([]);
        }

        var lines = text.Split('\n');
        var count = text[^1] == '\n' ? lines.Length - 1 : lines.Length;
        return new BlobLines([.. lines.Take(count).Select(line => line.TrimEnd('\r'))]);
    }

    /// <summary>Lines <paramref name="startLine"/> to <paramref name="endLine"/> (1-based, inclusive) joined with newlines.</summary>
    public string Slice(int startLine, int endLine) => string.Join('\n', lines.Skip(startLine - 1).Take(endLine - startLine + 1));
}
