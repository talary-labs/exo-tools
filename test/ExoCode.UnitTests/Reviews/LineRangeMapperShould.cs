using ExoCode.Reviews;

namespace ExoCode.UnitTests.Reviews;

public sealed class LineRangeMapperShould
{
    [Fact]
    public void ParseHunkHeaders_WithAndWithoutCounts()
    {
        const string diff = """
            diff --git a/1 b/2
            index 1111111..2222222 100644
            --- a/1
            +++ b/2
            @@ -3 +3 @@ class A
            -old
            +new
            @@ -9,0 +10,3 @@
            +a
            +b
            +c
            @@ -20,2 +22,0 @@
            -x
            -y
            """;

        var hunks = LineRangeMapper.ParseHunks(diff);

        hunks.ShouldBe([new DiffHunk(3, 1, 3, 1), new DiffHunk(9, 0, 10, 3), new DiffHunk(20, 2, 22, 0)]);
    }

    [Fact]
    public void IgnoreContentLinesThatLookLikeHeaders()
    {
        var hunks = LineRangeMapper.ParseHunks("@@ -1 +1 @@\n-@@ -5 +5 @@\n+@@ -6 +6 @@\n");

        hunks.ShouldHaveSingleItem().ShouldBe(new DiffHunk(1, 1, 1, 1));
    }

    [Theory]
    [InlineData("insert 3 lines above", "-9,0 +10,3", 40, 45, 43, 48)]
    [InlineData("delete 2 lines above", "-5,2 +4,0", 40, 45, 38, 43)]
    [InlineData("replace 1 line above with 4", "-5 +5,4", 40, 45, 43, 48)]
    [InlineData("change below", "-50 +50", 40, 45, 40, 45)]
    [InlineData("insert right before the range", "-39,0 +40,2", 40, 45, 42, 47)]
    [InlineData("insert right after the last line", "-45,0 +46,2", 40, 45, 40, 45)]
    [InlineData("several hunks above and below", "-1,0 +2,1;-10,3 +12,1;-60 +58,5", 40, 45, 39, 44)]
    public void MoveTheRange_WhenNoHunkTouchesIt(string because, string headers, int start, int end, int newStart, int newEnd)
    {
        var hunks = Hunks(headers);

        var mapped = LineRangeMapper.Map(hunks, start, end);

        mapped.ShouldBe(new MappedRange(newStart, newEnd), because);
    }

    [Theory]
    [InlineData("change inside", "-43 +43", 40, 45)]
    [InlineData("change on the first line", "-40 +40", 40, 45)]
    [InlineData("change on the last line", "-45 +45", 40, 45)]
    [InlineData("delete across the start", "-38,3 +38,0", 40, 45)]
    [InlineData("insert inside", "-42,0 +43,1", 40, 45)]
    [InlineData("insert after the first line", "-40,0 +41,1", 40, 45)]
    [InlineData("change a single line range", "-7 +7", 7, 7)]
    public void ReturnNull_WhenAHunkTouchesTheRange(string because, string headers, int start, int end) =>
        LineRangeMapper.Map(Hunks(headers), start, end).ShouldBeNull(because);

    private static IReadOnlyList<DiffHunk> Hunks(string headers) =>
        LineRangeMapper.ParseHunks(string.Join('\n', headers.Split(';').Select(header => $"@@ {header} @@")));
}
