using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Undo;
using Straylight.Tools.Builder.Formats;


using StbImageSharp;

namespace Straylight.Editor.Assets.Textures;

/// <summary>
/// The texture editor: a field for each setting of an image (its <c>.sltexture</c> beside it: compression, size limit, tint,
/// crop), held unsaved as it changes until saved or discarded, and a preview drawn on the CPU of what the build makes of the image.
/// </summary>
public sealed partial class TextureEditorViewModel : ObservableObject, IDisposable
{
    public const int PreviewSize = 256;

    private static readonly JsonWriterOptions WriterOptions = new() { Indented = true };

    private readonly UnsavedContent _content;
    private readonly Func<string, string> _findSource;
    private readonly FindContentFiles? _files;
    private readonly string _settingsPath;
    private object _settings = null!;

    /// <param name="findSource">The full path of a content file's source, which the preview decodes.</param>
    public TextureEditorViewModel(UnsavedContent content, string path, Func<string, string> findSource, FindContentFiles? files = null)
    {
        _content = content;
        _findSource = findSource;
        _files = files;
        Path = path;
        _settingsPath = TextureSettings.GetPath(path);

        Load();
        _content.Restored += HandleRestored;
    }

    /// <summary>The settings file's undo and redo steps.</summary>
    public UndoHistory History => _content.GetHistory(_settingsPath);

    /// <summary>The image being edited.</summary>
    public string Path { get; }

    public string Heading => System.IO.Path.GetFileName(Path);

    [ObservableProperty]
    public partial IReadOnlyList<FieldViewModel> Fields { get; set; } = [];

    /// <summary>The preview as Rgba8 pixels, <see cref="PreviewSize"/> square, or null with nothing to show.</summary>
    [ObservableProperty]
    public partial byte[]? PreviewPixels { get; set; }

    /// <summary>What the build makes of an image: its size and compression.</summary>
    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    /// <summary>Why there is no preview, if there isn't.</summary>
    [ObservableProperty]
    public partial string Status { get; set; } = "";

    [RelayCommand]
    public void Save()
    {
        try
        {
            _content.Save(_settingsPath);
            Status = "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Status = "Can't save " + _settingsPath + ": " + exception.Message;
        }
    }

    [RelayCommand]
    public void Discard()
    {
        _content.Discard(_settingsPath);
    }

    public void Dispose()
    {
        _content.Restored -= HandleRestored;
    }

    private void HandleRestored(string fullPath)
    {
        string settings = _content.GetFullPath(_settingsPath);
        if (ContentManager.PathComparer.Equals(settings, fullPath))
        {
            Load();
        }
    }

    private void Load()
    {
        _settings = Read(FormatsJsonContext.Default.TextureSettings) ?? new TextureSettings();
        Fields = CreateFields(FormatsJsonContext.Default.TextureSettings);

        ShowPreview();
    }

    private T? Read<T>(JsonTypeInfo<T> typeInfo)
        where T : class
    {
        byte[] contents;
        try
        {
            contents = _content.Read(_settingsPath);
        }
        catch (FileNotFoundException)
        {
            return null;
        }

        return JsonSerializer.Deserialize(contents, typeInfo);
    }

    private List<FieldViewModel> CreateFields<T>(JsonTypeInfo<T> typeInfo)
    {
        List<FieldViewModel> fields = [];
        foreach (JsonPropertyInfo info in typeInfo.Properties)
        {
            if (info.Name == "$schema" || info.Get is null)
            {
                continue;
            }

            ObjectProperty property = new(_settings, info, HandleEdited);
            FieldViewModel field = FieldFactory.Create(property, _files);
            fields.Add(field);
        }

        return fields;
    }

    private void HandleEdited()
    {
        byte[] contents = Write((TextureSettings)_settings);
        _content.Edit(_settingsPath, contents, Rewrite);
        ShowPreview();
    }

    private static byte[] Write(TextureSettings settings)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            JsonSerializer.Serialize(writer, settings, FormatsJsonContext.Default.TextureSettings);
        }

        return stream.ToArray();
    }

    private static byte[] Rewrite(byte[] contents)
    {
        TextureSettings read = JsonSerializer.Deserialize(contents, FormatsJsonContext.Default.TextureSettings) ?? new TextureSettings();
        return Write(read);
    }

    private void ShowPreview()
    {
        TextureEdits? decoded = Decode(Path);
        if (decoded is not { } source)
        {
            PreviewPixels = null;
            Summary = "";
            return;
        }

        Status = "";
        TextureSettings settings = (TextureSettings)_settings;
        TextureEdits edited = source.Apply(settings);
        string compression = settings.Compression == TextureCompression.Bc7 ? "BC7" : "uncompressed";
        if (settings.Mask)
        {
            Summary = $"{source.Width} × {source.Height}, 16-bit mask";
            PreviewPixels = Fit(source);
            return;
        }

        Summary = $"{edited.Width} × {edited.Height}, {compression}";
        PreviewPixels = Fit(edited);
    }

    /// <summary>The image's texels, or null when it can't be read, saying why.</summary>
    private TextureEdits? Decode(string? path)
    {
        if (path is null)
        {
            Status = "No image to show.";
            return null;
        }

        if (path.EndsWith(".reb", StringComparison.OrdinalIgnoreCase))
        {
            Status = "Paintings have no preview yet; the viewport shows them.";
            return null;
        }

        string fullPath = _findSource(path);
        try
        {
            byte[] encoded = File.ReadAllBytes(fullPath);
            ImageResult result = ImageResult.FromMemory(encoded, ColorComponents.RedGreenBlueAlpha);
            return new TextureEdits(result.Data, result.Width, result.Height);
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or ArgumentException)
        {
            Status = $"Can't read {path}: {exception.Message}";
            return null;
        }
    }

    /// <summary>The texels scaled to fit the preview, centred, transparent around them.</summary>
    private static byte[] Fit(TextureEdits image)
    {
        byte[] pixels = new byte[PreviewSize * PreviewSize * 4];
        float scale = (float)PreviewSize / Math.Max(image.Width, image.Height);
        int width = Math.Max((int)(image.Width * scale), 1);
        int height = Math.Max((int)(image.Height * scale), 1);
        int left = (PreviewSize - width) / 2;
        int top = (PreviewSize - height) / 2;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int sourceX = Math.Min((int)(x / scale), image.Width - 1);
                int sourceY = Math.Min((int)(y / scale), image.Height - 1);
                CopyTexel(image, sourceX, sourceY, pixels, left + x, top + y);
            }
        }

        return pixels;
    }

    private static void CopyTexel(TextureEdits image, int sourceX, int sourceY, byte[] pixels, int x, int y)
    {
        int source = (sourceY * image.Width + sourceX) * 4;
        int destination = (y * PreviewSize + x) * 4;
        Array.Copy(image.Rgba, source, pixels, destination, 4);
    }
}
