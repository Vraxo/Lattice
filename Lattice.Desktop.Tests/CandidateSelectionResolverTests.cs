namespace Lattice.Desktop.Tests;

public sealed class CandidateSelectionResolverTests
{
    [Theory]
    [InlineData("1", "a/Program.cs")]
    [InlineData("2!", "b/Program.cs")]
    [InlineData("`A/Program.cs`.", "a/Program.cs")]
    [InlineData("b\\Program.cs", "b/Program.cs")]
    [InlineData("'other/Program.cs'", "other/Program.cs")]
    public void ResolvesCandidateReplies(string reply, string expectedPath)
    {
        RecentFileContext context = RecentFileContext.Multiple(
            ["a/Program.cs", "b/Program.cs"], "Program.cs");

        bool resolved = CandidateSelectionResolver.TryResolveCandidateSelection(reply, context, out string? path);

        Assert.True(resolved);
        Assert.Equal(expectedPath, path);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("3")]
    [InlineData("-1")]
    [InlineData("other/Unrelated.cs")]
    public void RejectsInvalidCandidateReplies(string reply)
    {
        RecentFileContext context = RecentFileContext.Multiple(
            ["a/Program.cs", "b/Program.cs"], "Program.cs");

        Assert.False(CandidateSelectionResolver.TryResolveCandidateSelection(reply, context, out string? path));
        Assert.Null(path);
    }

    [Fact]
    public void DoesNotResolveWithoutMultipleFileContext()
    {
        Assert.False(CandidateSelectionResolver.TryResolveCandidateSelection("1", RecentFileContext.None, out _));
        Assert.False(CandidateSelectionResolver.TryResolveCandidateSelection(
            "a/Program.cs", RecentFileContext.Single("a/Program.cs"), out _));
    }

    [Fact]
    public void NumericRepliesRespectExistingDefaultDisplayLimitButPathsCanSelectBeyondIt()
    {
        string[] paths = Enumerable.Range(1, 11).Select(index => $"folder{index}/Program.cs").ToArray();
        RecentFileContext context = RecentFileContext.Multiple([.. paths]);

        Assert.True(CandidateSelectionResolver.TryResolveCandidateSelection("10", context, out string? tenth));
        Assert.Equal(paths[9], tenth);
        Assert.False(CandidateSelectionResolver.TryResolveCandidateSelection("11", context, out _));
        Assert.True(CandidateSelectionResolver.TryResolveCandidateSelection(paths[10], context, out string? last));
        Assert.Equal(paths[10], last);
    }

    [Theory]
    [InlineData("it", true)]
    [InlineData("THAT FILE", true)]
    [InlineData("that", true)]
    [InlineData("this file", true)]
    [InlineData("Program.cs", false)]
    public void RecognizesFollowUpReferences(string capturedValue, bool expected)
    {
        DesktopTurnEntry entry = new("show", DesktopTurnKind.AmbiguousInput, "clarify", null,
            CapturedValue: capturedValue);

        Assert.Equal(expected, CandidateSelectionResolver.IsFollowUpReferenceTurn(entry));
    }

    [Fact]
    public void RecognizesShowThatFilePatternWithoutCapturedValue()
    {
        DesktopTurnEntry entry = new("show that file", DesktopTurnKind.AmbiguousInput, "clarify", null,
            MatchedPatternId: DesktopPatternIds.ShowThatFile);

        Assert.True(CandidateSelectionResolver.IsFollowUpReferenceTurn(entry));
    }
}
