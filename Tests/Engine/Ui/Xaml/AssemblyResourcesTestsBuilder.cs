using FlickerVoid.Engine.Platform.Input;
using FlickerVoid.Engine.Ui.Xaml;

using Microsoft.Extensions.Logging;

using StbImageWriteSharp;

namespace FlickerVoid.Engine.Ui.Tests.Xaml;

/// <summary>
/// Starts Noesis reading the test assembly's resources, writes pictures into a temporary folder and lays out an image showing one at
/// its own size in a view without a GPU. Noesis's errors fail the test.
/// </summary>
internal sealed class AssemblyResourcesTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly RecordingLoggerProvider _logs = new();
    private readonly ILoggerFactory _loggerFactory;

    public AssemblyResourcesTestsBuilder()
    {
        Directory.CreateDirectory(_folder);
        _loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
        ILogger logger = _loggerFactory.CreateLogger("Noesis");
        NoesisRuntime.Start(logger);
        AssemblyResources.Use(typeof(AssemblyResourcesTestsBuilder).Assembly);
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
        _loggerFactory.Dispose();
        Directory.Delete(_folder, recursive: true);
        _logs.Errors.Should().BeEmpty("Noesis found every picture");
    }
}
