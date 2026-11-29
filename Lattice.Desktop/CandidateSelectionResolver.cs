using System.Globalization;

namespace Lattice.Desktop;

/// <summary>
/// Resolves conversational follow-ups: numeric or exact candidate replies and
/// pronoun references ("that file", "it") against the recent file context.
/// </summary>
internal static class CandidateSelectionResolver
{
    internal static bool TryResolveCandidateSelection(
        string requestText,
        RecentFileContext recentFileContext,
        out string? selectedRelativePath)
    {
        selectedRelativePath = null;
        if (recentFileContext.Kind != RecentFileContextKind.MultipleFiles
            || recentFileContext.CandidateRelativePaths.IsEmpty)
        {
            return false;
        }

        string normalized = NormalizeCandidateReply(requestText);
        if (string.IsNullOrEmpty(normalized))
        {
            return false;
        }

        if (int.TryParse(normalized, NumberStyles.None, CultureInfo.InvariantCulture, out int candidateNumber)
            && candidateNumber >= 1
            && candidateNumber <= Math.Min(
                recentFileContext.CandidateRelativePaths.Length,
                DesktopTurnPresenter.DefaultMaxDisplayedCandidatePaths))
        {
            selectedRelativePath = recentFileContext.CandidateRelativePaths[candidateNumber - 1];
            return true;
        }

        string? exactCandidate = recentFileContext.CandidateRelativePaths
            .FirstOrDefault(candidate => candidate.Equals(normalized, StringComparison.OrdinalIgnoreCase));
        if (exactCandidate is not null)
        {
            selectedRelativePath = exactCandidate;
            return true;
        }

        if (!string.IsNullOrEmpty(recentFileContext.AmbiguousFileName)
            && normalized.Contains('/', StringComparison.Ordinal)
            && Path.GetFileName(normalized).Equals(
                recentFileContext.AmbiguousFileName,
                StringComparison.OrdinalIgnoreCase))
        {
            selectedRelativePath = normalized;
            return true;
        }

        return false;
    }

    internal static bool IsFollowUpReferenceTurn(DesktopTurnEntry entry)
    {
        if (entry.MatchedPatternId == DesktopPatternIds.ShowThatFile)
        {
            return true;
        }

        return entry.CapturedValue is not null && IsFollowUpFileReference(entry.CapturedValue);
    }

    internal static bool IsFollowUpFileReference(string candidate)
    {
        return candidate.Equals("it", StringComparison.OrdinalIgnoreCase)
            || candidate.Equals("that", StringComparison.OrdinalIgnoreCase)
            || candidate.Equals("that file", StringComparison.OrdinalIgnoreCase)
            || candidate.Equals("this file", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeCandidateReply(string rawInput)
    {
        string value = RequestText.UnwrapMatchingQuotes(rawInput.Trim());
        while (value.Length > 1 && value[^1] is '.' or '?' or '!')
        {
            // Trim ordinary sentence-final punctuation, e.g. "Lattice.Desktop/Program.cs."
            value = value[..^1].TrimEnd();
            value = RequestText.UnwrapMatchingQuotes(value);
        }

        return value.Replace('\\', '/');
    }
}
