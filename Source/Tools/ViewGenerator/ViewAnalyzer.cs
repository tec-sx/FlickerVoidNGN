using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Tools.ViewGenerator;

/// <summary>
/// Checks a project's views and styles as it is built, and what they ask of their view models, so a mistake in one is told with its
/// file and line as a mistake in code is.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ViewAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
    {
        get
        {
            return ImmutableArray.Create(Problems.View);
        }
    }

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(Check);
    }

    private static void Check(CompilationAnalysisContext context)
    {
        List<AdditionalText> files = new List<AdditionalText>();
        foreach (AdditionalText file in context.Options.AdditionalFiles)
        {
            if (file.Path.EndsWith(ViewFiles.ViewExtension, StringComparison.Ordinal) || file.Path.EndsWith(ViewFiles.StyleExtension, StringComparison.Ordinal))
            {
                files.Add(file);
            }
        }

        if (files.Count == 0)
        {
            return;
        }

        ViewSet views = new ViewSet(files, context.CancellationToken);
        ViewChecker checker = new ViewChecker(views, context.Compilation);
        checker.Check(context.CancellationToken);
        for (int i = 0; i < checker.Found.Count; i++)
        {
            context.ReportDiagnostic(checker.Found[i]);
        }
    }
}
