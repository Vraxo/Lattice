using System.Collections.Immutable;
using Lattice.Core;

namespace Lattice.Desktop;

/// <summary>
/// Handles file-inspect intents: direct reads, basename fallback resolution,
/// and follow-up references against the recent file context.
/// </summary>
internal sealed class FileInspectHandler(DesktopTurnPresenter presenter, FileTurnPresenter filePresenter)
{
    private readonly DesktopTurnPresenter _presenter = presenter;
    private readonly FileTurnPresenter _filePresenter = filePresenter;

    internal DesktopTurnEntry ExecuteWithBasenameFallback(
        ConnectedWorkspace workspace,
        string requestText,
        string requestedPath,
        string patternId)
    {
        if (string.IsNullOrEmpty(requestedPath))
        {
            return _presenter.BuildUnsupportedEntry(
                workspace,
                requestText,
                "Which file in the connected workspace would you like me to open?",
                matchedPatternId: patternId);
        }

        // Exact relative path always takes precedence.
        DesktopTurnEntry directResult = ExecuteDirect(
            workspace,
            requestText,
            requestedPath,
            patternId);

        if (!WorkspaceFileLocator.IsBareFileName(requestedPath)
            || directResult.Kind != DesktopTurnKind.MissingFile)
        {
            return directResult;
        }

        // Preserve root-level precedence case-insensitively across platforms before nested lookup.
        Result<string> rootMatch = workspace.FileLocator.TryFindSingleRootFile(requestedPath);
        if (!rootMatch.IsSuccess)
        {
            return _filePresenter.MapFileError(workspace, requestText, requestedPath, patternId, rootMatch.Error!);
        }

        if (!string.IsNullOrEmpty(rootMatch.Value))
        {
            return ExecuteDirect(
                workspace,
                requestText,
                rootMatch.Value,
                patternId,
                capturedValueOverride: requestedPath);
        }

        WorkspaceFileLookupOutcome outcome = workspace.FileLocator.ResolveByFileName(requestedPath);
        return outcome switch
        {
            WorkspaceFileLookupFailed failed =>
                _filePresenter.MapFileError(workspace, requestText, requestedPath, patternId, failed.Error),
            WorkspaceFileMissing => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.MissingFile,
                $"I couldn't find a file named '{requestedPath}' anywhere in the connected workspace.",
                workspace.Root.FullPath,
                InspectedRelativePath: requestedPath,
                ErrorCode: FileToolErrorCodes.PathNotFound,
                MatchedPatternId: patternId,
                CapturedValue: requestedPath),
            WorkspaceFileFound found => ExecuteDirect(
                workspace,
                requestText,
                found.RelativePath,
                patternId,
                capturedValueOverride: requestedPath),
            WorkspaceFileAmbiguous ambiguous => _filePresenter.BuildMultipleBasenameMatchesEntry(
                workspace, requestText, requestedPath, patternId, ambiguous.Matches),
            WorkspaceFileLookupIncomplete incomplete => _filePresenter.BuildIncompleteBasenameLookupEntry(
                workspace, requestText, requestedPath, patternId, incomplete.Matches),
        };
    }

    internal DesktopTurnEntry ExecuteDirect(
        ConnectedWorkspace workspace,
        string requestText,
        string relativePath,
        string patternId,
        string? capturedValueOverride = null)
    {
        string capturedValue = capturedValueOverride ?? relativePath;
        if (string.IsNullOrEmpty(relativePath))
        {
            return _presenter.BuildUnsupportedEntry(
                workspace,
                requestText,
                "Which file in the connected workspace would you like me to open?",
                matchedPatternId: patternId);
        }

        if (!workspace.Registry.TryResolve(workspace.Toolset.Read, out ITool? readTool))
        {
            return new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.UnexpectedError,
                "File reading is currently unavailable in this workspace session.",
                workspace.Root.FullPath,
                InspectedRelativePath: relativePath,
                MatchedPatternId: patternId,
                CapturedValue: capturedValue);
        }

        ArgumentBag arguments = ArgumentBag.From(
        [
            new ArgumentEntry("path", ArgumentValue.FromString(relativePath)),
        ]);
        ToolInvocation invocation = ToolExecutor.Execute(readTool, arguments, workspace.Policy);
        if (invocation.Result.IsSuccess)
        {
            string contents = invocation.Result.Output!.AsString();
            int lines = contents.Length == 0 ? 0 : contents.Split('\n').Length;
            string lineLabel = lines == 1 ? "1 line" : $"{lines} lines";
            return new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.FileInspected,
                $"Here is '{relativePath}' ({lineLabel}).",
                workspace.Root.FullPath,
                InspectedRelativePath: relativePath,
                FileContents: contents,
                LineCount: lines,
                MatchedPatternId: patternId,
                CapturedValue: capturedValue);
        }

        return _filePresenter.MapFileError(workspace, requestText, relativePath, patternId, invocation.Result.Error!, capturedValue);
    }

    internal DesktopTurnEntry ExecuteFollowUp(
        ConnectedWorkspace workspace,
        string requestText,
        RecentFileContext recentFileContext,
        string patternId,
        string capturedReference)
    {
        if (recentFileContext.Kind == RecentFileContextKind.SingleFile
            && !string.IsNullOrWhiteSpace(recentFileContext.SingleRelativePath))
        {
            return ExecuteDirect(
                workspace,
                requestText,
                recentFileContext.SingleRelativePath,
                patternId,
                capturedValueOverride: capturedReference);
        }

        if (recentFileContext.Kind == RecentFileContextKind.MultipleFiles
            && !recentFileContext.CandidateRelativePaths.IsEmpty)
        {
            ImmutableArray<string> candidates = recentFileContext.CandidateRelativePaths;
            const int maxListed = 5;
            string listed = string.Join(
                ", ",
                candidates.Take(maxListed).Select(path => $"'{path}'"));
            string summary = candidates.Length <= maxListed
                ? $"Multiple files are in context ({listed}). Which file would you like me to open? Reply with its relative path."
                : $"Multiple files ({candidates.Length}) are in context, including {listed}. Which file would you like me to open? Reply with its relative path.";

            return new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.AmbiguousInput,
                summary,
                workspace.Root.FullPath,
                MatchedPatternId: patternId,
                CapturedValue: capturedReference);
        }

        return new DesktopTurnEntry(
            requestText,
            DesktopTurnKind.AmbiguousInput,
            "There isn't a single recent file in our conversation yet. Which file in the connected workspace would you like me to open?",
            workspace.Root.FullPath,
            MatchedPatternId: patternId,
            CapturedValue: capturedReference);
    }
}
