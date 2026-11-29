using System.Collections.Immutable;
using Lattice.CSharp;

namespace Lattice.Desktop;

internal static class CSharpStructurePresenter
{
    internal static string BuildCSharpStructureSummary(
        DesktopCSharpQueryKind queryKind,
        string target,
        ImmutableArray<CSharpDeclaration> declarations,
        CSharpWorkspaceStructure structure)
    {
        string summary = queryKind switch
        {
            DesktopCSharpQueryKind.ListTypes when declarations.IsEmpty =>
                $"I didn't find any C# type declarations in the {structure.SourceFilesRead} source files I inspected.",
            DesktopCSharpQueryKind.ListTypes =>
                $"I found {declarations.Length} C# type declarations across {structure.SourceFilesRead} source files.",
            DesktopCSharpQueryKind.ListClasses when declarations.IsEmpty =>
                $"I didn't find any C# classes or records in the {structure.SourceFilesRead} source files I inspected.",
            DesktopCSharpQueryKind.ListClasses =>
                $"I found {declarations.Length} C# classes and records across {structure.SourceFilesRead} source files.",
            DesktopCSharpQueryKind.FindDefinition when declarations.IsEmpty =>
                $"I couldn't find a C# declaration named '{target}' in the connected workspace.",
            DesktopCSharpQueryKind.FindDefinition =>
                declarations.Length == 1
                    ? $"I found one C# declaration named '{target}'."
                    : $"I found {declarations.Length} C# declarations named '{target}'.",
            DesktopCSharpQueryKind.ListMembers when declarations.IsEmpty =>
                $"I couldn't find any declared members for the C# type '{target}'.",
            DesktopCSharpQueryKind.ListMembers =>
                $"I found {declarations.Length} declared members of '{target}'.",
            _ => "I inspected the connected workspace's C# structure.",
        };

        if (structure.IsTruncated)
        {
            summary += " The scan reached a safety limit, so the results may be incomplete.";
        }

        if (structure.SourceFilesSkipped > 0)
        {
            summary += $" I skipped {structure.SourceFilesSkipped} source files that couldn't be read safely.";
        }

        if (structure.SyntaxErrorFiles > 0)
        {
            summary += $" {structure.SyntaxErrorFiles} inspected files contained syntax errors; Roslyn's recovered syntax was used where possible.";
        }

        return summary;
    }
}
