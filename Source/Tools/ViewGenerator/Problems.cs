using Microsoft.CodeAnalysis;

namespace Straylight.Tools.ViewGenerator;

/// <summary>What the build can find wrong with views and view models.</summary>
internal static class Problems
{
    private const string Category = "Views";

    public static readonly DiagnosticDescriptor NotPartial = new DiagnosticDescriptor(
        "SLV001",
        "A view model is partial",
        "'{0}' derives from ViewModel, so it is written 'partial class': the build writes the part that views read",
        Category,
        DiagnosticSeverity.Error,
        true);

    public static readonly DiagnosticDescriptor Nested = new DiagnosticDescriptor(
        "SLV002",
        "A view model is a class of its own",
        "'{0}' derives from ViewModel, so it is neither generic nor inside another class",
        Category,
        DiagnosticSeverity.Error,
        true);

    public static readonly DiagnosticDescriptor View = new DiagnosticDescriptor(
        "SLV003",
        "A view or a style is wrong",
        "{0}",
        Category,
        DiagnosticSeverity.Error,
        true);
}
