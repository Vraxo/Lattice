using System.Collections.Immutable;
using Lattice.Core;
using Lattice.CSharp;

namespace Lattice.Desktop;

internal sealed class CSharpStructureHandler(DesktopTurnPresenter presenter)
{
    internal static bool TryGetCSharpQueryKind(
        string patternId,
        out DesktopCSharpQueryKind queryKind)
    {
        queryKind = patternId switch
        {
            DesktopPatternIds.ListTypes => DesktopCSharpQueryKind.ListTypes,
            DesktopPatternIds.ListClasses or DesktopPatternIds.ListClassesShort => DesktopCSharpQueryKind.ListClasses,
            DesktopPatternIds.FindDefinition or DesktopPatternIds.FindDeclaration => DesktopCSharpQueryKind.FindDefinition,
            DesktopPatternIds.ListMembers or DesktopPatternIds.ShowMembers or DesktopPatternIds.WhatMembers => DesktopCSharpQueryKind.ListMembers,
            _ => (DesktopCSharpQueryKind)(-1),
        };

        return Enum.IsDefined(queryKind);
    }

    internal DesktopTurnEntry Execute(
        ConnectedWorkspace workspace,
        string requestText,
        string patternId,
        DesktopCSharpQueryKind queryKind,
        string? rawTarget)
    {
        string target = RequestText.UnwrapMatchingQuotes(rawTarget ?? string.Empty);
        if ((queryKind is DesktopCSharpQueryKind.FindDefinition or DesktopCSharpQueryKind.ListMembers)
            && string.IsNullOrWhiteSpace(target))
        {
            string prompt = queryKind == DesktopCSharpQueryKind.FindDefinition
                ? "Which C# identifier would you like me to locate?"
                : "Which C# type would you like me to inspect?";
            return presenter.BuildUnsupportedEntry(workspace, requestText, prompt, matchedPatternId: patternId);
        }

        Result<CSharpWorkspaceStructure> inspected = workspace.CSharpStructureInspector.Inspect();
        if (!inspected.IsSuccess)
        {
            return new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.InspectError,
                "I couldn't inspect C# source files in the connected workspace.",
                workspace.Root.FullPath,
                ErrorCode: inspected.Error!.Code,
                MatchedPatternId: patternId,
                CapturedValue: target);
        }

        CSharpWorkspaceStructure structure = inspected.Value;
        IEnumerable<CSharpDeclaration> selected = queryKind switch
        {
            DesktopCSharpQueryKind.ListTypes => structure.SafeDeclarations.Where(IsTypeDeclaration),
            DesktopCSharpQueryKind.ListClasses => structure.SafeDeclarations.Where(
                declaration => declaration.Kind is "class" or "record"),
            DesktopCSharpQueryKind.FindDefinition => structure.SafeDeclarations.Where(
                declaration => declaration.Name.Equals(target, StringComparison.OrdinalIgnoreCase)),
            DesktopCSharpQueryKind.ListMembers => FindMembers(structure.SafeDeclarations, target),
            _ => [],
        };
        ImmutableArray<CSharpDeclaration> declarations = [.. selected
            .OrderBy(declaration => declaration.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(declaration => declaration.Line)
            .ThenBy(declaration => declaration.Column),];

        string summary = CSharpStructurePresenter.BuildCSharpStructureSummary(queryKind, target, declarations, structure);
        return new DesktopTurnEntry(
            requestText,
            DesktopTurnKind.CSharpStructureResults,
            summary,
            workspace.Root.FullPath,
            MatchedPatternId: patternId,
            CapturedValue: target,
            Declarations: declarations,
            StructureSourceFileCount: structure.SourceFilesRead,
            StructureSkippedFileCount: structure.SourceFilesSkipped,
            StructureSyntaxErrorFiles: structure.SyntaxErrorFiles,
            StructureIsTruncated: structure.IsTruncated);
    }

    private static IEnumerable<CSharpDeclaration> FindMembers(
        ImmutableArray<CSharpDeclaration> declarations,
        string typeName)
    {
        CSharpDeclaration[] matchingTypes = [.. declarations.Where(
            declaration => IsTypeDeclaration(declaration)
                && declaration.Name.Equals(typeName, StringComparison.OrdinalIgnoreCase)),];
        if (matchingTypes.Length == 0)
        {
            return [];
        }

        return declarations.Where(declaration =>
            declaration.ContainingType is not null
            && declaration.ContainingType.Equals(typeName, StringComparison.OrdinalIgnoreCase)
            && matchingTypes.Any(typeDeclaration =>
                typeDeclaration.Namespace.Equals(declaration.Namespace, StringComparison.Ordinal)));
    }

    private static bool IsTypeDeclaration(CSharpDeclaration declaration)
    {
        return declaration.Kind is "class" or "record" or "record struct" or "struct" or "interface" or "enum" or "delegate";
    }
}
