using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Straylight.Tools.ViewGenerator;

/// <summary>Writes the part of each view model that views read, as its project is compiled.</summary>
[Generator]
public sealed class ModelGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<ModelSource?> models = context.SyntaxProvider.CreateSyntaxProvider(HasBase, ReadModel);
        context.RegisterSourceOutput(models, WriteModel);
    }

    private static bool HasBase(SyntaxNode node, CancellationToken cancellation)
    {
        ClassDeclarationSyntax? declaration = node as ClassDeclarationSyntax;
        return declaration != null && declaration.BaseList != null;
    }

    private static ModelSource? ReadModel(GeneratorSyntaxContext context, CancellationToken cancellation)
    {
        ClassDeclarationSyntax declaration = (ClassDeclarationSyntax)context.Node;
        INamedTypeSymbol? type = context.SemanticModel.GetDeclaredSymbol(declaration, cancellation) as INamedTypeSymbol;
        if (type == null || type.IsAbstract || !ModelReader.IsModel(type) || !IsFirst(type, declaration))
        {
            return null;
        }

        return ModelWriter.Write(type, declaration);
    }

    // A class in several files can name what it derives from in more than one of them.
    private static bool IsFirst(INamedTypeSymbol type, ClassDeclarationSyntax declaration)
    {
        foreach (SyntaxReference reference in type.DeclaringSyntaxReferences)
        {
            ClassDeclarationSyntax? other = reference.GetSyntax() as ClassDeclarationSyntax;
            if (other != null && other.BaseList != null)
            {
                return ReferenceEquals(other, declaration);
            }
        }

        return false;
    }

    private static void WriteModel(SourceProductionContext context, ModelSource? model)
    {
        if (model == null)
        {
            return;
        }

        if (model.Problem != null)
        {
            context.ReportDiagnostic(model.Problem);
            return;
        }

        SourceText text = SourceText.From(model.Text, Encoding.UTF8);
        context.AddSource(model.FileName, text);
    }
}
