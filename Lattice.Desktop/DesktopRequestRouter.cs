using Lattice.Core;

namespace Lattice.Desktop;

internal sealed class DesktopRequestRouter(
    FileInspectHandler files,
    FindSymbolHandler search,
    CSharpStructureHandler structure,
    DesktopTurnPresenter presenter)
{
    internal DesktopTurnEntry Execute(
        ConnectedWorkspace workspace,
        string requestText,
        RequestInterpretation interpretation,
        RecentFileContext recentFileContext)
    {
        IntentMatch match = interpretation.Match!;
        if (CSharpStructureHandler.TryGetCSharpQueryKind(match.PatternId, out DesktopCSharpQueryKind structureQuery))
        {
            string? target = match.Slot?.Value.Trim();
            return structure.Execute(workspace, requestText, match.PatternId, structureQuery, target);
        }

        if (interpretation.Intent == RequestIntentKind.InspectPath)
        {
            if (match.PatternId == DesktopPatternIds.ShowThatFile)
            {
                return files.ExecuteFollowUp(
                    workspace,
                    requestText,
                    recentFileContext,
                    match.PatternId,
                    capturedReference: "that file");
            }

            if (match.Slot is not null)
            {
                string requestedPath = RequestText.UnwrapMatchingQuotes(match.Slot.Value.Trim());
                if (CandidateSelectionResolver.IsFollowUpFileReference(requestedPath))
                {
                    return files.ExecuteFollowUp(
                        workspace,
                        requestText,
                        recentFileContext,
                        match.PatternId,
                        requestedPath);
                }

                return files.ExecuteWithBasenameFallback(
                    workspace,
                    requestText,
                    requestedPath,
                    match.PatternId);
            }
        }

        if (interpretation.Intent == RequestIntentKind.FindSymbol && match.Slot is not null)
        {
            if (match.PatternId == DesktopPatternIds.BroadFind)
            {
                string target = RequestText.UnwrapMatchingQuotes(match.Slot.Value.Trim());
                return presenter.BuildUnsupportedEntry(
                    workspace,
                    requestText,
                    $"I'm not sure whether you want to open a file or search for occurrences of '{target}'. Try asking \"Where does {target} appear?\" or \"Show me {target}\".",
                    matchedPatternId: match.PatternId,
                    capturedValue: target);
            }

            string symbol = RequestText.UnwrapMatchingQuotes(match.Slot.Value.Trim());
            return search.Execute(workspace, requestText, interpretation, symbol, match.PatternId);
        }

        if (interpretation.Intent is RequestIntentKind.Question or RequestIntentKind.Explanation)
        {
            return presenter.BuildUnsupportedEntry(
                workspace,
                requestText,
                $"I can't explain code behavior or answer open-ended conceptual questions — I only report directly observed workspace files and literal text matches. {DesktopTurnPresenter.CapabilitiesHelpText}",
                matchedPatternId: match.PatternId,
                capturedValue: match.Slot?.Value);
        }

        return presenter.BuildUnsupportedEntry(
            workspace,
            requestText,
            $"I'm not able to handle that request yet. {DesktopTurnPresenter.CapabilitiesHelpText}",
            matchedPatternId: match.PatternId,
            capturedValue: match.Slot?.Value);
    }
}
