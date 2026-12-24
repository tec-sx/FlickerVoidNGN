using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Straylight.Tools.ViewGenerator.Tests;

/// <summary>A view's or style's file as a project hands it to the compiler.</summary>
internal sealed class TextFile(string path, string text) : AdditionalText
{
    public override string Path => path;

    public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
}
