using Lattice.Core;

namespace Lattice.Desktop;

internal sealed class DesktopRequestProcessor
{
    internal const int DefaultMaxDisplayedCandidatePaths = DesktopTurnPresenter.DefaultMaxDisplayedCandidatePaths;

    private readonly DesktopTurnPresenter _presenter;
    private readonly FileInspectHandler _files;
    private readonly DesktopRequestRouter _router;

    public DesktopRequestProcessor(
        RequestInterpreter? interpreter = null,
        int maxDisplayedCandidatePaths = DefaultMaxDisplayedCandidatePaths)
    {
        Interpreter = interpreter ?? InterpreterFactory.CreateDefault();
        _presenter = new DesktopTurnPresenter();
        _files = new FileInspectHandler(_presenter, new FileTurnPresenter(maxDisplayedCandidatePaths));
        _router = new DesktopRequestRouter(
            _files, new FindSymbolHandler(_presenter), new CSharpStructureHandler(_presenter), _presenter);
    }

    public static DesktopRequestProcessor Default { get; } = new();

    public RequestInterpreter Interpreter { get; }

    public DesktopTurnEntry Execute(
        ConnectedWorkspace? workspace,
        string rawRequest,
        RecentFileContext? recentFileContext = null)
    {
        string requestText = rawRequest?.Trim() ?? string.Empty;
        if (workspace is null)
        {
            return new DesktopTurnEntry(
                requestText,
                DesktopTurnKind.InvalidWorkspace,
                "I'm not connected to a workspace yet. Connect a local project folder in the header bar above, then ask me about a file or identifier.",
                WorkspacePath: null);
        }

        RecentFileContext activeContext = recentFileContext ?? RecentFileContext.None;
        RequestInterpretation interpretation = Interpreter.Interpret(requestText);
        if (interpretation.Kind == IntentMatchKind.Unknown
            && CandidateSelectionResolver.TryResolveCandidateSelection(requestText, activeContext, out string? selectedRelativePath))
        {
            return _files.ExecuteDirect(
                workspace,
                requestText,
                selectedRelativePath!,
                DesktopPatternIds.CandidateSelection);
        }

        return interpretation.Kind switch
        {
            IntentMatchKind.Ambiguous => _presenter.BuildAmbiguousEntry(workspace, requestText, interpretation),
            IntentMatchKind.MissingValue => _presenter.BuildMissingValueEntry(workspace, requestText, interpretation),
            IntentMatchKind.Unknown => _presenter.BuildUnsupportedEntry(
                workspace,
                requestText,
                $"I'm not able to answer that kind of request yet. {DesktopTurnPresenter.CapabilitiesHelpText}"),
            IntentMatchKind.Matched => _router.Execute(workspace, requestText, interpretation, activeContext),
            _ => _presenter.BuildUnsupportedEntry(
                workspace,
                requestText,
                $"I'm not able to answer that kind of request yet. {DesktopTurnPresenter.CapabilitiesHelpText}"),
        };
    }
}
