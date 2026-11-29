using System.Collections.Immutable;
using System.Text;
using Lattice.Core;

namespace Lattice.Desktop;

/// <summary>Formats file lookup candidates and maps workspace file errors to desktop replies.</summary>
internal sealed class FileTurnPresenter(int maxDisplayedCandidatePaths)
{
    private readonly int _maxDisplayedCandidatePaths = Math.Max(1, maxDisplayedCandidatePaths);

    internal DesktopTurnEntry BuildIncompleteBasenameLookupEntry(
        ConnectedWorkspace workspace,
        string requestText,
        string requestedFileName,
        string patternId,
        WorkspaceFileLookupResult lookup)
    {
        DesktopTurnEntry entry = BuildMultipleBasenameMatchesEntry(
            workspace, requestText, requestedFileName, patternId, lookup);
        string lead = $"The filename scan reached its limit and may be incomplete. I found at least {lookup.TotalMatches} files named '{requestedFileName}'. Please provide an explicit relative path or select a listed candidate.";
        string candidates = string.Join("", lookup.SafeRelativePaths.Take(_maxDisplayedCandidatePaths)
            .Select((path, index) => $"\n{index + 1}. {path}"));
        return entry with { Summary = lead + candidates, LeadSummary = lead };
    }

    internal DesktopTurnEntry BuildMultipleBasenameMatchesEntry(
        ConnectedWorkspace workspace,
        string requestText,
        string requestedFileName,
        string patternId,
        WorkspaceFileLookupResult lookup)
    {
        ImmutableArray<string> displayed = [.. lookup.SafeRelativePaths.Take(_maxDisplayedCandidatePaths)];
        int omittedCount = Math.Max(0, lookup.TotalMatches - displayed.Length);

        string lead;
        if (lookup.HasMoreMatches)
        {
            lead =
                $"I found more than {lookup.TotalMatches} files named '{requestedFileName}' in the connected workspace (showing the first {displayed.Length}; at least {omittedCount} more omitted). Which file would you like me to open? Reply with one of the relative paths below:";
        }
        else if (omittedCount > 0)
        {
            string omittedLabel = omittedCount == 1 ? "1 more omitted" : $"{omittedCount} more omitted";
            lead =
                $"I found {lookup.TotalMatches} files named '{requestedFileName}' in the connected workspace (showing the first {displayed.Length}; {omittedLabel}). Which file would you like me to open? Reply with one of the relative paths below:";
        }
        else
        {
            lead =
                $"I found {lookup.TotalMatches} files named '{requestedFileName}' in the connected workspace. Which file would you like me to open? Reply with one of the relative paths below:";
        }

        StringBuilder fullSummary = new(lead);
        for (int i = 0; i < displayed.Length; i++)
        {
            fullSummary.Append('\n').Append(i + 1).Append(". ").Append(displayed[i]);
        }

        return new DesktopTurnEntry(
            requestText,
            DesktopTurnKind.AmbiguousInput,
            fullSummary.ToString(),
            workspace.Root.FullPath,
            MatchedPatternId: patternId,
            CapturedValue: requestedFileName,
            CandidatePaths: displayed,
            AllCandidatePaths: lookup.SafeRelativePaths,
            TotalCandidateCount: lookup.TotalMatches,
            HasMoreCandidates: lookup.HasMoreMatches,
            LeadSummary: lead);
    }

    internal DesktopTurnEntry MapFileError(
        ConnectedWorkspace workspace,
        string requestText,
        string relativePath,
        string patternId,
        Error error,
        string? capturedValueOverride = null)
    {
        string capturedValue = capturedValueOverride ?? relativePath;
        return error.Code switch
        {
            FileToolErrorCodes.PathNotFound => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.MissingFile,
                $"'{relativePath}' was not found in the connected workspace. Check the relative path and try again.",
                workspace.Root.FullPath,
                InspectedRelativePath: relativePath,
                ErrorCode: error.Code,
                MatchedPatternId: patternId,
                CapturedValue: capturedValue),
            FileToolErrorCodes.PathOutsideRoot => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.AccessRejected,
                $"I can only read files inside the connected workspace folder, so I can't open '{relativePath}'. Please give me a relative path within this project.",
                workspace.Root.FullPath,
                InspectedRelativePath: relativePath,
                ErrorCode: error.Code,
                MatchedPatternId: patternId,
                CapturedValue: capturedValue),
            FileToolErrorCodes.ReparsePointNotAllowed => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.AccessRejected,
                $"I can't open '{relativePath}' because symbolic links and reparse points are blocked for workspace safety.",
                workspace.Root.FullPath,
                InspectedRelativePath: relativePath,
                ErrorCode: error.Code,
                MatchedPatternId: patternId,
                CapturedValue: capturedValue),
            FileToolErrorCodes.NotAFile => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.InspectError,
                $"'{relativePath}' is a directory, not a file. Ask me to open a specific file inside that folder instead.",
                workspace.Root.FullPath,
                InspectedRelativePath: relativePath,
                ErrorCode: error.Code,
                MatchedPatternId: patternId,
                CapturedValue: capturedValue),
            FileToolErrorCodes.FileTooLarge => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.InspectError,
                $"'{relativePath}' is larger than the {ReadFileTool.MaxBytes:N0}-byte limit for inline viewing.",
                workspace.Root.FullPath,
                InspectedRelativePath: relativePath,
                ErrorCode: error.Code,
                MatchedPatternId: patternId,
                CapturedValue: capturedValue),
            FileToolErrorCodes.EncodingInvalid => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.InspectError,
                $"'{relativePath}' isn't valid UTF-8 text, so I can't display its contents safely.",
                workspace.Root.FullPath,
                InspectedRelativePath: relativePath,
                ErrorCode: error.Code,
                MatchedPatternId: patternId,
                CapturedValue: capturedValue),
            _ => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.InspectError,
                $"I couldn't read '{relativePath}' due to a file-access error in the workspace.",
                workspace.Root.FullPath,
                InspectedRelativePath: relativePath,
                ErrorCode: error.Code,
                MatchedPatternId: patternId,
                CapturedValue: capturedValue),
        };
    }
}
