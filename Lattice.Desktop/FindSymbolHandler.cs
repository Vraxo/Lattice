using Lattice.Core;

namespace Lattice.Desktop;

internal sealed class FindSymbolHandler(DesktopTurnPresenter presenter)
{
    internal DesktopTurnEntry Execute(
        ConnectedWorkspace workspace,
        string requestText,
        RequestInterpretation interpretation,
        string symbol,
        string patternId)
    {
        if (string.IsNullOrEmpty(symbol))
        {
            return presenter.BuildUnsupportedEntry(
                workspace,
                requestText,
                "Which identifier would you like me to look for? Try asking \"Where does WorkspaceRoot appear?\"",
                matchedPatternId: patternId);
        }

        if (symbol.Any(char.IsWhiteSpace))
        {
            return presenter.BuildUnsupportedEntry(
                workspace,
                requestText,
                $"I can search for one identifier name at a time, and '{symbol}' contains spaces. Ask about a single type, member, or token name instead.",
                matchedPatternId: patternId,
                capturedValue: symbol);
        }

        RequestInterpretation normalizedInterpretation =
            interpretation.Match!.Slot!.Value == symbol
                ? interpretation
                : RequestInterpretation.Matched(
                    interpretation.Text,
                    new IntentMatch(
                        patternId,
                        RequestIntentKind.FindSymbol,
                        new IntentSlot(interpretation.Match.Slot.Name, symbol)));

        EvidenceAnswer answer = workspace.QuestionAnswerer.Answer(normalizedInterpretation);
        return answer.Status switch
        {
            EvidenceAnswerStatus.Answered => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.SearchResults,
                SearchResultPresenter.FormatSearchAnsweredSummary(symbol, answer.Evidence),
                workspace.Root.FullPath,
                SearchQuery: symbol,
                Evidence: answer.Evidence,
                MatchedPatternId: patternId,
                CapturedValue: symbol),
            EvidenceAnswerStatus.InsufficientEvidence when answer.Text.StartsWith(
                "No occurrences of ",
                StringComparison.Ordinal) => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.NoMatches,
                $"I searched the connected workspace and found no literal source-text occurrences of '{symbol}'.",
                workspace.Root.FullPath,
                SearchQuery: symbol,
                MatchedPatternId: patternId,
                CapturedValue: symbol),
            EvidenceAnswerStatus.InsufficientEvidence => new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.InspectError,
                $"I couldn't complete the search for '{symbol}' due to a workspace read error.",
                workspace.Root.FullPath,
                SearchQuery: symbol,
                MatchedPatternId: patternId,
                CapturedValue: symbol),
            _ => presenter.BuildUnsupportedEntry(
                workspace,
                requestText,
                $"I couldn't run that search request. {DesktopTurnPresenter.CapabilitiesHelpText}",
                matchedPatternId: patternId,
                capturedValue: symbol),
        };
    }
}
