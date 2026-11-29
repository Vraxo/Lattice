using Lattice.Core;

namespace Lattice.Desktop;

/// <summary>
/// Composition-root factory for the default <see cref="RequestInterpreter"/>.
/// Loads and parses the intent pattern catalog from disk.
/// </summary>
internal static class InterpreterFactory
{
    internal static RequestInterpreter CreateDefault()
    {
        string candidate = Path.Combine(AppContext.BaseDirectory, "config", "nlp", "patterns.json");
        if (!File.Exists(candidate))
        {
            throw new FileNotFoundException(
                $"Intent pattern configuration was not found at '{candidate}'.",
                candidate);
        }

        Result<IntentPatternCatalog> parsed = IntentPatternCatalogParser.Parse(File.ReadAllText(candidate));
        if (!parsed.IsSuccess)
        {
            throw new InvalidOperationException(
                $"Intent pattern configuration failed to parse: {parsed.Error!.Message}");
        }

        return new RequestInterpreter(parsed.Value);
    }
}
