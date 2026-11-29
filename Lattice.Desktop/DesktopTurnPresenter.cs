using System.Collections.Immutable;
using Lattice.Core;

namespace Lattice.Desktop;

/// <summary>
/// Builds user-facing <see cref="DesktopTurnEntry"/> results: summaries, clarifications,
/// and interpretation errors. Contains no workspace I/O or intent routing.
/// </summary>
internal sealed class DesktopTurnPresenter
{
    internal const int DefaultMaxDisplayedCandidatePaths = 10;
    internal const string CapabilitiesHelpText =
        "I can open UTF-8 files (for example, \"Show me README.md\"), search literal source text, and inspect C# declarations (for example, \"What classes are in this project?\", \"Where is WorkspaceRoot defined?\", or \"Show me the members of WorkspaceRoot\").";

    internal DesktopTurnEntry BuildUnsupportedEntry(
        ConnectedWorkspace workspace,
        string requestText,
        string message,
        string? matchedPatternId = null,
        string? capturedValue = null)
    {
        return new DesktopTurnEntry(
            requestText,
            DesktopTurnKind.UnsupportedInput,
            message,
            workspace.Root.FullPath,
            MatchedPatternId: matchedPatternId,
            CapturedValue: capturedValue);
    }

    internal DesktopTurnEntry BuildAmbiguousEntry(
        ConnectedWorkspace workspace,
        string requestText,
        RequestInterpretation interpretation)
    {
        ImmutableArray<RequestIntentKind> intents = [.. interpretation.Candidates
            .Select(candidate => candidate.Intent)
            .Distinct(),];
        string? sharedTarget = interpretation.Candidates
            .Select(candidate => candidate.Slot?.Value.Trim())
            .Where(value => !string.IsNullOrEmpty(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .SingleOrDefault();

        string question;
        if (sharedTarget is not null
            && intents.Contains(RequestIntentKind.InspectPath)
            && intents.Contains(RequestIntentKind.FindSymbol))
        {
            question =
                $"Did you want me to open the file '{sharedTarget}' or search where the identifier '{sharedTarget}' appears in this project?";
        }
        else if (sharedTarget is not null && intents.Contains(RequestIntentKind.InspectPath))
        {
            question =
                $"Did you want me to open the file '{sharedTarget}'? Ask \"Show me {sharedTarget}\" to view its contents, or ask where an identifier appears.";
        }
        else
        {
            ClarificationRequest? clarification = ClarificationGenerator.TryCreate(interpretation);
            question = clarification?.Question
                ?? "Could you clarify whether you want to open a specific file or search where an identifier appears in this project?";
        }

        return new DesktopTurnEntry(
            requestText,
            DesktopTurnKind.AmbiguousInput,
            question,
            workspace.Root.FullPath);
    }

    internal DesktopTurnEntry BuildMissingValueEntry(
        ConnectedWorkspace workspace,
        string requestText,
        RequestInterpretation interpretation)
    {
        string message = interpretation.Intent switch
        {
            RequestIntentKind.InspectPath =>
                "Which file in the connected workspace would you like me to open? Include its name or relative path, such as \"Show me Program.cs\" or \"Show me README.md\".",
            RequestIntentKind.FindSymbol =>
                "Which identifier would you like me to search for in this project? For example, ask \"Where does WorkspaceRoot appear?\"",
            _ =>
                $"Could you be a bit more specific? {CapabilitiesHelpText}",
        };
        return new DesktopTurnEntry(
            requestText,
            DesktopTurnKind.UnsupportedInput,
            message,
            workspace.Root.FullPath,
            MatchedPatternId: interpretation.Match?.PatternId);
    }
}
