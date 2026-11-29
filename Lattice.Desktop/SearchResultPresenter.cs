using System.Collections.Immutable;
using Lattice.Core;

namespace Lattice.Desktop;

internal static class SearchResultPresenter
{
    internal static string FormatSearchAnsweredSummary(
        string symbol,
        ImmutableArray<EvidenceReference> evidence)
    {
        int occurrenceCount = evidence.Length;
        int fileCount = evidence
            .Select(reference => reference.RelativePath)
            .Distinct(StringComparer.Ordinal)
            .Count();
        string occurrencePhrase = occurrenceCount == 1
            ? "1 matching occurrence"
            : $"{occurrenceCount} matching occurrences";
        if (fileCount == 1)
        {
            return $"I found {occurrencePhrase} of '{symbol}' in 1 file.";
        }

        return $"I found {occurrencePhrase} of '{symbol}' across {fileCount} files.";
    }
}
