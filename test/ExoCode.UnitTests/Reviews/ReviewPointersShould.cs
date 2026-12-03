using Microsoft.Extensions.DependencyInjection;
using ExoCode.Reviews;
using ExoCode.UnitTests.Support;
using static ExoCode.UnitTests.Support.ReviewTestKit;

namespace ExoCode.UnitTests.Reviews;

public sealed class ReviewPointersShould : IAsyncLifetime
{
    private CommentFixture fixture = null!;

    private ReviewPointers Pointers => fixture.Services.GetRequiredService<ReviewPointers>();

    private OpenReview Review => fixture.Review;

    private string PageAddress => $"http://127.0.0.1:5173/reviews/{Review.Id}";

    public async ValueTask InitializeAsync() => fixture = await CommentFixture.CreateAsync();

    public ValueTask DisposeAsync()
    {
        fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ReturnTheLinkToTheLines_AndThatNoPageIsOpen()
    {
        var result = await Pointers.PointAsync(Review, "src/a.cs", null, 7, null, Ct);

        result.ShouldBe(new PointResult($"{PageAddress}?file=src/a.cs&lines=7&side=head", false));
    }

    [Fact]
    public async Task OfferTheLinesToTheOpenPage_AndSayItIsOpen()
    {
        using var page = fixture.Services.GetRequiredService<ReviewEvents>().Subscribe(Review.Id);

        var result = await Pointers.PointAsync(Review, "src/a.cs", "head", 40, 52, Ct);

        result.PageOpen.ShouldBeTrue();
        page.Reader.TryRead(out var update).ShouldBeTrue();
        update.ShouldBe(AgentPointed.AtLines(Review.Id, "src/a.cs", "head", 40, 52));
    }

    [Fact]
    public async Task LeaveTheTokenOutOfTheLink()
    {
        var result = await Pointers.PointAsync(Review, "src/a.cs", "head", 1, 2, Ct);

        result.Url.ShouldNotContain("token");
        result.Url.ShouldNotContain("test");
    }

    [Fact]
    public async Task EncodeThePathButKeepItsSlashes()
    {
        fixture.Repo.Write("src/my file#1.cs", "x\n").Commit();
        await fixture.Registry.RefreshNowAsync(Review, Ct);

        var result = await Pointers.PointAsync(Review, "src/my file#1.cs", "head", 1, 1, Ct);

        result.Url.ShouldBe($"{PageAddress}?file=src/my%20file%231.cs&lines=1&side=head");
    }

    [Fact]
    public async Task PointAtAnUnchangedFileAndTheBaseSide()
    {
        var unchanged = await Pointers.PointAsync(Review, "src/b.cs", "head", 3, 4, Ct);
        var baseSide = await Pointers.PointAsync(Review, "src/a.cs", "base", 1, 1, Ct);

        unchanged.Url.ShouldEndWith("?file=src/b.cs&lines=3-4&side=head");
        baseSide.Url.ShouldEndWith("?file=src/a.cs&lines=1&side=base");
    }

    [Fact]
    public async Task RefuseAFileNotInTheRepo_NamingIt()
    {
        var refused = await Should.ThrowAsync<ReviewRequestException>(
            () => Pointers.PointAsync(Review, "src/missing.cs", "head", 1, 1, Ct));

        refused.Code.ShouldBe("invalid-file");
        refused.Message.ShouldContain("src/missing.cs");
    }

    [Theory]
    [InlineData(61, 61)]
    [InlineData(0, 1)]
    [InlineData(10, 9)]
    public async Task RefuseLinesOutsideTheFile_NamingItsLineCount(int startLine, int endLine)
    {
        var refused = await Should.ThrowAsync<ReviewRequestException>(
            () => Pointers.PointAsync(Review, "src/a.cs", "head", startLine, endLine, Ct));

        refused.Code.ShouldBe("invalid-lines");
        refused.Message.ShouldContain("60 lines");
    }

    [Fact]
    public async Task RefuseAnUnknownSide()
    {
        var refused = await Should.ThrowAsync<ReviewRequestException>(
            () => Pointers.PointAsync(Review, "src/a.cs", "left", 1, 1, Ct));

        refused.Code.ShouldBe("invalid-side");
    }

    [Fact]
    public void ReturnALinkPatternWithPlaceholders() =>
        Pointers.LinkPattern("d95c7a612889").ShouldBe("http://127.0.0.1:5173/reviews/d95c7a612889?file={path}&lines={start}-{end}&side=head");
}
