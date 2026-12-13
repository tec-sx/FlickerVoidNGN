using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;

using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging;

using StbImageWriteSharp;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>
/// Starts Noesis reading the test assembly's resources, writes pictures into a temporary folder and lays out an image showing one at
/// its own size in a view without a GPU; writes XAML into a source folder beside them, which Noesis reads in place of the assembly's
/// once asked to, and shows a view of it. Noesis's errors fail the test.
/// </summary>
internal sealed class AssemblyResourcesTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly RecordingLoggerProvider _logs = new();
    private readonly ILoggerFactory _loggerFactory;
    private readonly InputState _input = new();
    private XamlView? _view;

    public AssemblyResourcesTestsBuilder()
    {
        Directory.CreateDirectory(_folder);
        _loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
        ILogger logger = _loggerFactory.CreateLogger("Noesis");
        NoesisRuntime.Start(logger);
        AssemblyResources.Use(typeof(AssemblyResourcesTestsBuilder).Assembly);
    }

    private string SourceFolder => Path.Combine(_folder, "Source");

    /// <summary>A data context for a view, which Noesis hands back as it was given.</summary>
    public sealed class ViewModel
    {
    }

    /// <summary>The root of the view shown, which Noesis keeps as it makes the view again.</summary>
    public Noesis.FrameworkElement Shown => _view!.View.Content;

    /// <summary>A view of one text block named Text, showing the text.</summary>
    public static string Label(string text) => $"""
        <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
              xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <TextBlock x:Name="Text" Text="{text}" />
        </Grid>
        """;

    /// <summary>Loads the view at a path, as a game loads its views, and gives the text of its text block named Text.</summary>
    public static string LoadText(string path)
    {
        Noesis.FrameworkElement view = (Noesis.FrameworkElement)Noesis.GUI.LoadXaml(path);
        return TextOf(view);
    }

    /// <summary>An assembly made in memory whose metadata names the folder as the one its XAML is written in.</summary>
    public static Assembly AssemblyNaming(string folder)
    {
        ConstructorInfo metadata = typeof(AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)])!;
        CustomAttributeBuilder attribute = new(metadata, [AssemblyResources.SourceFolderKey, folder]);
        AssemblyName name = new("Interface" + Guid.NewGuid().ToString("N"));
        return AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run, [attribute]);
    }

    /// <summary>Writes a XAML file into the source folder, at its path there.</summary>
    public void WriteSource(string path, string xaml)
    {
        string file = Path.Combine(SourceFolder, path);
        string folder = Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(file, xaml);
    }

    /// <summary>Has Noesis read XAML from the source folder before the test assembly's resources.</summary>
    public void UseSourceFolder()
    {
        Directory.CreateDirectory(SourceFolder);
        AssemblyResources.Use(typeof(AssemblyResourcesTestsBuilder).Assembly, SourceFolder);
    }

    /// <summary>Loads the view at a path into a view without a GPU, its data context the given one, and updates it once.</summary>
    public Noesis.FrameworkElement ShowView(string path, object dataContext)
    {
        Noesis.FrameworkElement content = (Noesis.FrameworkElement)Noesis.GUI.LoadXaml(path);
        content.DataContext = dataContext;
        _view = new XamlView(content, 200, 200);
        _view.Update(_input, 1f / 60);
        return content;
    }

    /// <summary>
    /// Has saved files made again and updates the view as a game does each frame, until its text changes or the time is up, and gives
    /// the text then.
    /// </summary>
    public string ReloadUntilChanged(TimeSpan limit)
    {
        string before = TextOf(Shown);
        string text = before;
        Stopwatch elapsed = Stopwatch.StartNew();
        while (text == before && elapsed.Elapsed < limit)
        {
            AssemblyResources.ReloadSaved();
            _view!.Update(_input, 1f / 60);
            text = TextOf(Shown);
            Thread.Sleep(5);
        }

        return text;
    }

    /// <summary>Writes a grey PNG of the size into the folder and gives its file URI, with the query after it.</summary>
    public string WritePicture(string name, int width, int height, string query = "")
    {
        string path = Path.Combine(_folder, name);
        byte[] pixels = new byte[width * height * 3];
        Array.Fill(pixels, (byte)128);
        using (FileStream stream = File.Create(path))
        {
            ImageWriter writer = new();
            writer.WritePng(pixels, width, height, ColorComponents.RedGreenBlue, stream);
        }

        Uri uri = new(path);
        return uri.AbsoluteUri + query;
    }

    /// <summary>The size an image shows the picture at, laid out in a view.</summary>
    public (float Width, float Height) Show(string picture)
    {
        string xaml = $"""
            <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                  xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Image x:Name="Picture" Stretch="None" Source="{picture}" HorizontalAlignment="Left" VerticalAlignment="Top" />
            </Grid>
            """;
        Noesis.FrameworkElement content = (Noesis.FrameworkElement)Noesis.GUI.ParseXaml(xaml);
        using XamlView view = new(content, 200, 200);
        InputState input = new();
        view.Update(input, 1f / 60);
        Noesis.Image image = (Noesis.Image)content.FindName("Picture");
        return (image.DesiredSize.Width, image.DesiredSize.Height);
    }

    public void Dispose()
    {
        _view?.Dispose();
        AssemblyResources.Use(typeof(AssemblyResourcesTestsBuilder).Assembly, null);
        _loggerFactory.Dispose();
        Directory.Delete(_folder, recursive: true);
        _logs.Errors.Should().BeEmpty("Noesis read every file");
    }

    private static string TextOf(Noesis.FrameworkElement view)
    {
        Noesis.TextBlock text = (Noesis.TextBlock)view.FindName("Text");
        return text.Text;
    }
}
