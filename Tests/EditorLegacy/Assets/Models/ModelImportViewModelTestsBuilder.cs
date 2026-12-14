using System.Text.Json;

using FlickerVoid.EditorLegacy.Assets.Models;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Models;

/// <summary>
/// Builds the asset browser over a temporary content folder, with test models outside it to import, and opens the import
/// popup by importing them.
/// </summary>
internal sealed class ModelImportViewModelTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly string _content;
    private readonly string _outside;
    private ContentManager? _manager;

    public ModelImportViewModelTestsBuilder()
    {
        _content = Path.Combine(_folder, "Content");
        _outside = Path.Combine(_folder, "Outside");
        Directory.CreateDirectory(_content);
        Directory.CreateDirectory(_outside);
    }

    public ModelImportViewModelTestsBuilder WithFolder(string path)
    {
        Directory.CreateDirectory(Path.Combine(_content, path));
        return this;
    }

    public ModelImportViewModelTestsBuilder WithFile(string path, string text)
    {
        string fullPath = Path.Combine(_content, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, text);
        return this;
    }

    /// <summary>A model in the content folder that was never imported from outside it.</summary>
    public ModelImportViewModelTestsBuilder WithModel(string path, Action<TestModel> make)
    {
        string fullPath = Path.Combine(_content, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        TestModel model = new();
        make(model);
        model.Write(fullPath);
        return this;
    }

    /// <summary>A skeleton file of the joints, by name, each under the one before.</summary>
    public ModelImportViewModelTestsBuilder WithSkeleton(string path, params string[] joints)
    {
        List<string> entries = [];
        for (int joint = 0; joint < joints.Length; joint++)
        {
            string parent = joint == 0 ? "" : $", \"parent\": \"{joints[joint - 1]}\"";
            entries.Add($"{{\"name\": \"{joints[joint]}\"{parent}}}");
        }

        return WithFile(path, $"{{\"joints\": [{string.Join(", ", entries)}]}}");
    }

    /// <summary>A model outside the content folder, answering its full path.</summary>
    public string WriteOutside(string name, Action<TestModel> make)
    {
        string fullPath = Path.Combine(_outside, name);
        TestModel model = new();
        make(model);
        model.Write(fullPath);
        return fullPath;
    }

    public string WriteOutside(string name, string text)
    {
        string fullPath = Path.Combine(_outside, name);
        File.WriteAllText(fullPath, text);
        return fullPath;
    }

    /// <summary>What the preview's fake draws every time.</summary>
    public static byte[] PreviewPixels { get; } = [1, 2, 3, 4];

    public AssetBrowserViewModel Build()
    {
        _manager = new ContentManager(_content);
        return new AssetBrowserViewModel(_manager);
    }

    /// <summary>Writes the watching builder's status and reports it changed, as the content watcher would.</summary>
    public void WriteBuildStatus(ContentBuildStatus status)
    {
        status.Write(_content);
        _manager!.NotifyChanged(ContentBuildStatus.FileName);
    }

    /// <summary>Leaves the model built, as the content build does.</summary>
    public void WriteBuilt(string modelPath)
    {
        string built = Path.ChangeExtension(modelPath, ".fvmodel");
        File.WriteAllText(Path.Combine(_content, built), "");
    }

    /// <summary>Gives the browser a fake preview for its popups, which draws <see cref="PreviewPixels"/>.</summary>
    public IModelPreview WithPreview(AssetBrowserViewModel browser)
    {
        IModelPreview preview = Substitute.For<IModelPreview, IDisposable>();
        preview.Render(Arg.Any<ModelPreviewView>(), Arg.Any<float>(), Arg.Any<int>(), Arg.Any<int>()).Returns(PreviewPixels);
        browser.ModelPreviews = () => preview;
        return preview;
    }

    /// <summary>Imports the files into the folder and answers the popup the import opens.</summary>
    public static ModelImportViewModel Import(AssetBrowserViewModel browser, string folder, params string[] fullPaths)
    {
        browser.Import(fullPaths, folder);
        return browser.ModelImport ?? throw new InvalidOperationException("The import opened no popup.");
    }

    public bool Exists(string path) => File.Exists(Path.Combine(_content, path));

    /// <summary>Deletes a file from the content's source folder, as one gone outside the editor.</summary>
    public void Delete(string path) => File.Delete(Path.Combine(_content, path));

    public byte[] ReadBytes(string path) => File.ReadAllBytes(Path.Combine(_content, path));

    public ModelImportSettings ReadSettings(string modelPath)
    {
        string text = File.ReadAllText(Path.Combine(_content, ModelImportSettings.GetPath(modelPath)));
        return JsonSerializer.Deserialize(text, RenderingJsonContext.Default.ModelImportSettings)!;
    }

    public ClipFile ReadClip(string path)
    {
        string text = File.ReadAllText(Path.Combine(_content, path));
        return JsonSerializer.Deserialize(text, AnimationJsonContext.Default.ClipFile)!;
    }

    public string ReadText(string path) => File.ReadAllText(Path.Combine(_content, path));

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }
}
