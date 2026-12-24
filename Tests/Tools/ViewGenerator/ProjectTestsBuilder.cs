extern alias elements;

using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Straylight.Tools.ViewGenerator.Tests;

/// <summary>A project of view models and views written in a test, built with the generator and the check.</summary>
internal sealed class ProjectTestsBuilder
{
    private const string Usings = """
        using System;
        using System.Collections.Generic;
        using System.Numerics;
        using Straylight.Framework.Elements.Models;
        using Straylight.Framework.Painting.Shapes;
        using Straylight.Framework.Texts;

        """;

    private static readonly MetadataReference[] References = FindReferences();

    private readonly List<AdditionalText> _files = [];
    private string _code = "namespace Game;";

    /// <summary>The files the project declares its models in.</summary>
    public ProjectTestsBuilder WithCode(string code)
    {
        _code = code;
        return this;
    }

    public ProjectTestsBuilder WithFile(string path, string text)
    {
        _files.Add(new TextFile("/game/Views/" + path, text));
        return this;
    }

    /// <summary>What the generator wrote and what is wrong in the project then.</summary>
    public (Compilation Project, string[] Problems) Generate()
    {
        SyntaxTree code = CSharpSyntaxTree.ParseText(Usings + _code, path: "Models.cs", cancellationToken: TestContext.Current.CancellationToken);
        CSharpCompilationOptions options = new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);
        CSharpCompilation project = CSharpCompilation.Create("Game", [code], References, options);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new ModelGenerator());
        driver.RunGeneratorsAndUpdateCompilation(project, out Compilation built, out ImmutableArray<Diagnostic> told, TestContext.Current.CancellationToken);
        IEnumerable<Diagnostic> wrong = built.GetDiagnostics(TestContext.Current.CancellationToken).Where(problem => problem.Severity >= DiagnosticSeverity.Warning);
        return (built, told.Concat(wrong).Select(problem => problem.ToString()).ToArray());
    }

    /// <summary>Builds the project and makes one of its models.</summary>
    public elements::Straylight.Framework.Elements.Models.ViewModel Make(string name)
    {
        (Compilation project, string[] problems) = Generate();
        problems.Should().BeEmpty();
        using MemoryStream file = new MemoryStream();
        project.Emit(file, cancellationToken: TestContext.Current.CancellationToken).Success.Should().BeTrue();
        file.Position = 0;
        Assembly assembly = new AssemblyLoadContext(name, isCollectible: true).LoadFromStream(file);
        return (elements::Straylight.Framework.Elements.Models.ViewModel)Activator.CreateInstance(assembly.GetType(name)!)!;
    }

    /// <summary>What the check says of the project's views, "path(line,column): problem".</summary>
    public async Task<string[]> Check()
    {
        (Compilation project, string[] problems) = Generate();
        problems.Should().BeEmpty();
        CompilationWithAnalyzers check = project.WithAnalyzers([new ViewAnalyzer()], new AnalyzerOptions([.. _files]));
        ImmutableArray<Diagnostic> found = await check.GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
        return found.Select(Describe).ToArray();
    }

    private static string Describe(Diagnostic problem)
    {
        FileLinePositionSpan place = problem.Location.GetLineSpan();
        string path = place.Path.Replace("/game/Views/", string.Empty, StringComparison.Ordinal);
        return $"{path}({place.StartLinePosition.Line + 1},{place.StartLinePosition.Character + 1}): {problem.GetMessage()}";
    }

    private static MetadataReference[] FindReferences()
    {
        // Loaded, so the platform and the Framework are among what the test program can hand on.
        typeof(elements::Straylight.Framework.Elements.ViewScreen).Assembly.Should().NotBeNull();
        string paths = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return paths.Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is "System.Runtime.dll" or "System.Collections.dll" or "System.Private.CoreLib.dll" or "System.Numerics.Vectors.dll" or "netstandard.dll"
                || Path.GetFileName(path).StartsWith("Straylight.Framework", StringComparison.Ordinal))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();
    }
}
