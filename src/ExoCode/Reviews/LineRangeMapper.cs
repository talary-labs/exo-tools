using System.Globalization;
using System.Text.RegularExpressions;

namespace ExoCode.Reviews;

/// <summary>One hunk of a zero-context diff: old lines <c>a..a+b-1</c> became new lines <c>c..c+d-1</c>.</summary>
/// <remarks>A hunk with <see cref="OldCount"/> zero inserts after old line <see cref="OldStart"/>.</remarks>
public sealed record DiffHunk(int OldStart, int OldCount, int NewStart, int NewCount);

/// <summary>Where a line range lands in the new version of a file, or null when its lines changed.</summary>
public sealed record MappedRange(int StartLine, int EndLine);

/// <summary>Carries a line range across a zero-context diff.</summary>
public static partial class LineRangeMapper
{
    public static IReadOnlyList<DiffHunk> ParseHunks(string diff)
    {
        List<DiffHunk> hunks = [];
        foreach (var line in diff.Split('\n'))
        {
            var match = HunkHeader().Match(line);
            if (match.Success)
            {
                hunks.Add(new DiffHunk(Number(match, 1), Count(match, 2), Number(match, 3), Count(match, 4)));
            }
        }

        return hunks;

        static int Number(Match match, int group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

        static int Count(Match match, int group) => match.Groups[group].Success ? Number(match, group) : 1;
    }

    /// <summary>The range <paramref name="startLine"/>..<paramref name="endLine"/> after the hunks; null when a hunk touches it.</summary>
    public static MappedRange? Map(IReadOnlyList<DiffHunk> hunks, int startLine, int endLine)
    {
        var shift = 0;
        foreach (var hunk in hunks)
        {
            if (hunk.OldCount > 0)
            {
                var oldEnd = hunk.OldStart + hunk.OldCount - 1;
                if (hunk.OldStart <= endLine && oldEnd >= startLine)
                {
                    return null;
                }

                if (oldEnd < startLine)
                {
                    shift += hunk.NewCount - hunk.OldCount;
                }
            }
            else
            {
                // An insertion after the range's last line leaves the range whole.
                if (startLine <= hunk.OldStart && hunk.OldStart < endLine)
                {
                    return null;
                }

                if (hunk.OldStart < startLine)
                {
                    shift += hunk.NewCount;
                }
            }
        }

        return new MappedRange(startLine + shift, endLine + shift);
    }

    [GeneratedRegex(@"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@")]
    private static partial Regex HunkHeader();
}
