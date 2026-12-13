using QBSharp.Core.Diagnostics;

namespace CyberQuest.Engine.Scripting;

/// <summary>A problem found in a story file (syntax, runtime while loading, or a broken reference). Positions are 1-based.</summary>
public sealed record StoryDiagnostic(string File, int Line, int Column, int Length, bool IsError, string Code, string Message)
{
    public override string ToString() => $"{File}({Line},{Column}): {(IsError ? "error" : "warning")} {Code}: {Message}";

    internal static StoryDiagnostic From(ScriptDiagnostic d) => new(
        d.Span.File, d.Span.Start.Line, d.Span.Start.Column, Math.Max(1, d.Span.Length),
        d.Severity == DiagnosticSeverity.Error, d.Code, d.Message);
}

/// <summary>Thrown when a story cannot be loaded; carries the located problems.</summary>
public sealed class StoryLoadException(IReadOnlyList<StoryDiagnostic> diagnostics)
    : Exception(string.Join(Environment.NewLine, diagnostics.Select(d => d.ToString())))
{
    public IReadOnlyList<StoryDiagnostic> Diagnostics { get; } = diagnostics;
}
