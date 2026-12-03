using System.Text;
using ExoCode.Git;

namespace ExoCode.Reviews;

public enum ReviewSide
{
    Base,
    Head,
}

public static class ReviewSides
{
    /// <summary>The side named <c>head</c> or <c>base</c>; a missing name gives <paramref name="missing"/> when set.</summary>
    /// <exception cref="ReviewRequestException">The name is not a side.</exception>
    public static ReviewSide Parse(string? side, ReviewSide? missing = null) => side switch
    {
        "head" => ReviewSide.Head,
        "base" => ReviewSide.Base,
        null when missing is { } fallback => fallback,
        _ => throw ReviewRequestException.Invalid("invalid-side", "Side must be 'head' or 'base'."),
    };
}

/// <summary>One side of a file. <see cref="Content"/> is null when binary, large without force, or absent.</summary>
public sealed record FileContent(string Path, ReviewSide Side, bool Binary, bool Large, long Size, string? Content);

/// <summary>The bytes of an image file and the media type to serve them as.</summary>
public sealed record ImageContent(byte[] Bytes, string ContentType);

/// <summary>The image files the page shows as pictures, by extension.</summary>
public static class ImageTypes
{
    private static readonly Dictionary<string, string> ByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".bmp"] = "image/bmp",
        [".ico"] = "image/x-icon",
        [".avif"] = "image/avif",
        [".svg"] = "image/svg+xml",
    };

    /// <summary>The media type of an image path; null for any other file.</summary>
    public static string? Of(string path) => ByExtension.GetValueOrDefault(Path.GetExtension(path));
}

/// <summary>Reads file content of a review from git objects, never from the working tree.</summary>
public sealed class ReviewContentReader(GitReader git)
{
    private const int BinarySniffBytes = 8000;

    /// <summary>
    /// One side of a changed file or of a file in the branch tip; null when the path is in neither. With
    /// <paramref name="version"/>, that blob of the file instead, as a commit view shows it; null when the repo lacks it.
    /// </summary>
    public async Task<FileContent?> ReadAsync(
        OpenReview review, string path, ReviewSide side, bool force, CancellationToken cancellationToken, string? version = null)
    {
        if (await FindBlobAsync(review, path, side, version, cancellationToken) is not { } found)
        {
            return null;
        }

        var (blob, knownBinary) = found;
        var snapshot = review.Snapshot;
        if (blob is null)
        {
            return new FileContent(path, side, knownBinary, false, 0, null);
        }

        var root = snapshot.RepoRoot;
        var size = (await git.BlobSizesAsync(root, [blob], cancellationToken)).GetValueOrDefault(blob);
        if (knownBinary)
        {
            return new FileContent(path, side, true, size > GitReader.LargeFileBytes, size, null);
        }

        if (size > GitReader.LargeFileBytes && !force)
        {
            return new FileContent(path, side, false, true, size, null);
        }

        var bytes = await git.ReadBlobAsync(root, blob, cancellationToken);
        if (bytes.AsSpan(0, Math.Min(bytes.Length, BinarySniffBytes)).Contains((byte)0))
        {
            return new FileContent(path, side, true, size > GitReader.LargeFileBytes, size, null);
        }

        var text = Decode(bytes);
        var large = size > GitReader.LargeFileBytes || CountLines(text) > GitReader.LargeFileLines;
        return new FileContent(path, side, false, large, size, large && !force ? null : text);
    }

    /// <summary>
    /// The bytes of one side of an image file, found as <see cref="ReadAsync"/> finds content; null when the file is not
    /// an image, is absent on that side, or is larger than <see cref="MaxImageBytes"/>.
    /// </summary>
    public async Task<ImageContent?> ReadImageAsync(
        OpenReview review, string path, ReviewSide side, string? version, CancellationToken cancellationToken)
    {
        if (ImageTypes.Of(path) is not { } contentType
            || await FindBlobAsync(review, path, side, version, cancellationToken) is not { Blob: { } blob })
        {
            return null;
        }

        var root = review.Snapshot.RepoRoot;
        var size = (await git.BlobSizesAsync(root, [blob], cancellationToken)).GetValueOrDefault(blob);
        return size > MaxImageBytes ? null : new ImageContent(await git.ReadBlobAsync(root, blob, cancellationToken), contentType);
    }

    /// <summary>The largest image the page shows.</summary>
    public const long MaxImageBytes = 10 * 1024 * 1024;

    /// <summary>The blob of the file on that side, null when the file is absent there; null overall when the review lacks the path or version.</summary>
    private async Task<(string? Blob, bool KnownBinary)?> FindBlobAsync(
        OpenReview review, string path, ReviewSide side, string? version, CancellationToken cancellationToken)
    {
        var snapshot = review.Snapshot;
        if (version is not null && (snapshot.FindFile(path) is not { } own || version != (side == ReviewSide.Base ? own.BaseBlob : own.HeadBlob)))
        {
            return IsObjectId(version) && (await git.BlobSizesAsync(snapshot.RepoRoot, [version], cancellationToken)).ContainsKey(version)
                ? (version, false)
                : null;
        }

        if (snapshot.FindFile(path) is { } changed)
        {
            return (side == ReviewSide.Base ? changed.BaseBlob : changed.HeadBlob, changed.Binary);
        }

        // An unchanged file has the same blob at the merge base as at the tip.
        var tree = await review.TreeAsync(git, cancellationToken);
        var file = tree.FirstOrDefault(entry => string.Equals(entry.Path, path, StringComparison.Ordinal));
        return file is null ? null : (file.Blob, false);
    }

    private static bool IsObjectId(string value) => value.Length is 40 or 64 && value.All(Uri.IsHexDigit);

    private static string Decode(byte[] bytes)
    {
        var span = bytes.AsSpan();
        return Encoding.UTF8.GetString(span.StartsWith(Encoding.UTF8.Preamble) ? span[Encoding.UTF8.Preamble.Length..] : span);
    }

    private static int CountLines(string text)
    {
        if (text.Length == 0)
        {
            return 0;
        }

        var newlines = text.AsSpan().Count('\n');
        return text[^1] == '\n' ? newlines : newlines + 1;
    }
}
