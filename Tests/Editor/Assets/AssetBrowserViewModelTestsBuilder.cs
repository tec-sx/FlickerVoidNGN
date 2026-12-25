using System;
using System.IO;

using Straylight.Tools.Builder.Formats;

using Straylight.Editor.Core.Music;

namespace Straylight.Editor.Assets.Tests;

/// <summary>Builds the asset browser over a temporary content folder.</summary>
internal sealed class AssetBrowserViewModelTestsBuilder : IDisposable
{
    public const int PlayedSound = 7;

    private const string CodeFolderName = "_Code";
    private const string ContentFolderName = "_Content";

    private readonly string _folder;

    public AssetBrowserViewModelTestsBuilder()
    {
        string folderName = Path.GetRandomFileName();
        _folder = Path.Combine(Path.GetTempPath(), folderName);
        Directory.CreateDirectory(_folder);
    }

    /// <summary>What the browser plays a sound through; each play answers sound 7, which plays until the test says.</summary>
    public ISoundPreview Sounds { get; } = Substitute.For<ISoundPreview>();

    public AssetBrowserViewModelTestsBuilder WithFile(string path, string text = "{}")
    {
        string fullPath = Path.Combine(_folder, path);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(fullPath, text);
        return this;
    }

    /// <summary>A file in a source folder that the content folder's build manifest says is built into the output folder.</summary>
    public AssetBrowserViewModelTestsBuilder WithSourceFile(string outputFolder, string path)
    {
        string source = Path.Combine(_folder, "_Source");
        string fullPath = Path.Combine(source, path);
        Directory.CreateDirectory(source);
        File.WriteAllText(fullPath, "{}");
        string manifest = Path.Combine(_folder, ContentBuildManifest.FileName);
        File.WriteAllLines(manifest, new string[] { "folder=" + source + "|" + outputFolder });
        return this;
    }

    /// <summary>A file in the project's code folder, which the browser shows as its Code root.</summary>
    /// <summary>Copies the Creatures kit's skeletons into the content, where a game built on them holds them.</summary>
    public AssetBrowserViewModelTestsBuilder WithBodySkeletons()
    {
        string[] bodies = new string[] { "Biped", "Quadruped", "Volant" };
        for (int index = 0; index < bodies.Length; index++)
        {
            string source = Path.Combine(AppContext.BaseDirectory, "Content", "Kits", "Creatures", bodies[index]);
            string[] files = Directory.GetFiles(source, "*.slskeleton");
            for (int file = 0; file < files.Length; file++)
            {
                string text = File.ReadAllText(files[file]);
                string name = Path.GetFileName(files[file]);
                WithFile("Kits/Creatures/" + bodies[index] + "/" + name, text);
            }
        }

        return this;
    }

    public AssetBrowserViewModelTestsBuilder WithCodeFile(string path, string text = "")
    {
        string codePath = Path.Combine(CodeFolderName, path);
        return WithFile(codePath, text);
    }

    /// <summary>A file in the content folder that <see cref="BuildWithCode"/> browses.</summary>
    public AssetBrowserViewModelTestsBuilder WithContentFile(string path)
    {
        string contentPath = Path.Combine(ContentFolderName, path);
        return WithFile(contentPath);
    }

    /// <summary>Makes the content one built from a folder beside it and from the content of a kit copied into the code folder, with a material in it.</summary>
    public AssetBrowserViewModelTestsBuilder WithCopiedKit()
    {
        WithCodeFile("Handling/Hand.cs");
        WithCodeFile("Handling/Content/Aim.slmat", "{}");
        string kit = Path.Combine(_folder, CodeFolderName, "Handling", "Content");
        string[] manifest = new string[] { "folder=" + Path.Combine(_folder, "Content") + "|", "folder=" + kit + "|Kits/Handling" };
        return WithFile(Path.Combine(ContentFolderName, ContentBuildManifest.FileName), string.Join('\n', manifest));
    }

    public AssetBrowserViewModel Build()
    {
        ContentManager content = new ContentManager(_folder);
        return new AssetBrowserViewModel(content);
    }

    public AssetBrowserViewModel Build(out UnsavedContent edits)
    {
        ContentManager disk = new ContentManager(_folder);
        edits = new UnsavedContent(disk);
        return new AssetBrowserViewModel(edits);
    }

    /// <summary>The browser with <see cref="Sounds"/> to play through, playing whatever it starts.</summary>
    public AssetBrowserViewModel BuildWithSounds()
    {
        Sounds.PlayOnce(Arg.Any<string>()).Returns(PlayedSound);
        Sounds.IsPlaying(Arg.Any<int>()).Returns(true);
        AssetBrowserViewModel browser = Build();
        browser.Sounds = GetSounds;
        return browser;
    }

    /// <summary>Lets the sound the browser plays reach its end.</summary>
    public void EndSounds()
    {
        Sounds.IsPlaying(Arg.Any<int>()).Returns(false);
    }

    /// <summary>The browser over the content folder and the code folder.</summary>
    public AssetBrowserViewModel BuildWithCode()
    {
        string code = Path.Combine(_folder, CodeFolderName);
        Directory.CreateDirectory(code);
        string contentFolder = Path.Combine(_folder, ContentFolderName);
        ContentManager content = new ContentManager(contentFolder);
        return new AssetBrowserViewModel(content, code);
    }

    public string ReadFile(string path)
    {
        string fullPath = Path.Combine(_folder, path);
        return File.ReadAllText(fullPath);
    }

    public string ReadCodeFile(string path)
    {
        string codePath = Path.Combine(CodeFolderName, path);
        return ReadFile(codePath);
    }

    public bool Exists(string path)
    {
        string fullPath = Path.Combine(_folder, path);
        return File.Exists(fullPath);
    }

    public bool CodeFileExists(string path)
    {
        string codePath = Path.Combine(CodeFolderName, path);
        return Exists(codePath);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    private ISoundPreview GetSounds()
    {
        return Sounds;
    }
}
