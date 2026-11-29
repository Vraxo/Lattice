using Lattice.Core;

namespace Lattice.Desktop.Tests;

public sealed class RequestDecompositionTests
{
    [Theory]
    [InlineData("\" Program.cs \"", "Program.cs")]
    [InlineData("'Program.cs'", "Program.cs")]
    [InlineData("`Program.cs`", "Program.cs")]
    [InlineData("\"Program.cs'", "\"Program.cs'")]
    [InlineData("", "")]
    public void SlotNormalizationPreservesQuoteRules(string input, string expected)
    {
        Assert.Equal(expected, RequestText.UnwrapMatchingQuotes(input));
    }

    [Theory]
    [InlineData(DesktopPatternIds.ListTypes, (int)DesktopCSharpQueryKind.ListTypes)]
    [InlineData(DesktopPatternIds.ListClasses, (int)DesktopCSharpQueryKind.ListClasses)]
    [InlineData(DesktopPatternIds.ListClassesShort, (int)DesktopCSharpQueryKind.ListClasses)]
    [InlineData(DesktopPatternIds.FindDefinition, (int)DesktopCSharpQueryKind.FindDefinition)]
    [InlineData(DesktopPatternIds.FindDeclaration, (int)DesktopCSharpQueryKind.FindDefinition)]
    [InlineData(DesktopPatternIds.ListMembers, (int)DesktopCSharpQueryKind.ListMembers)]
    [InlineData(DesktopPatternIds.ShowMembers, (int)DesktopCSharpQueryKind.ListMembers)]
    [InlineData(DesktopPatternIds.WhatMembers, (int)DesktopCSharpQueryKind.ListMembers)]
    public void CSharpHandlerRecognizesAllPatternAliases(string patternId, int expected)
    {
        Assert.True(CSharpStructureHandler.TryGetCSharpQueryKind(patternId, out DesktopCSharpQueryKind actual));
        Assert.Equal((DesktopCSharpQueryKind)expected, actual);
    }

    [Fact]
    public void NonStructurePatternsAreNotClaimedByCSharpHandler()
    {
        Assert.False(CSharpStructureHandler.TryGetCSharpQueryKind(DesktopPatternIds.BroadFind, out _));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void CandidatePresenterLimitsDisplayWithoutLosingSelectionMetadata(int limit, int expectedDisplayed)
    {
        using DesktopTempWorkspace directory = new();
        ConnectedWorkspace workspace = new(new WorkspaceRoot(directory.Path));
        WorkspaceFileLookupResult lookup = new("Program.cs", ["a/Program.cs", "b/Program.cs"], 2);
        FileTurnPresenter presenter = new(limit);

        DesktopTurnEntry entry = presenter.BuildMultipleBasenameMatchesEntry(
            workspace, "show Program.cs", "Program.cs", "inspect", lookup);

        Assert.Equal(expectedDisplayed, entry.SafeCandidatePaths.Length);
        Assert.Equal(lookup.SafeRelativePaths, entry.SafeAllCandidatePaths);
        Assert.Equal(2, entry.TotalCandidateCount);
        Assert.Equal("Program.cs", entry.CapturedValue);
        Assert.Equal("inspect", entry.MatchedPatternId);
        Assert.StartsWith(entry.LeadSummary!, entry.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void DirectFileHandlerRetainsContentsAndCapturedReference()
    {
        using DesktopTempWorkspace directory = new();
        directory.WriteFile("src/Test.cs", "first\nsecond");
        ConnectedWorkspace workspace = new(new WorkspaceRoot(directory.Path));
        FileInspectHandler handler = new(new DesktopTurnPresenter(), new FileTurnPresenter(10));

        DesktopTurnEntry entry = handler.ExecuteFollowUp(
            workspace, "show it", RecentFileContext.Single("src/Test.cs"), "inspect", "it");

        Assert.Equal(DesktopTurnKind.FileInspected, entry.Kind);
        Assert.Equal("src/Test.cs", entry.InspectedRelativePath);
        Assert.Equal("first\nsecond", entry.FileContents);
        Assert.Equal(2, entry.LineCount);
        Assert.Equal("it", entry.CapturedValue);
        Assert.Equal("Here is 'src/Test.cs' (2 lines).", entry.Summary);
    }
}
