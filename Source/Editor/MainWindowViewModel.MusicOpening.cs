using System.ComponentModel;
using System.IO;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Music;
using Straylight.Editor.Core.Music;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tags;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Documents;
using Straylight.Editor.Music.Files;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    private readonly HashSet<string> _openMusic = new HashSet<string>(ContentManager.PathComparer);
    private MusicPreview? _musicPreview;
    private bool _noMusicPreview;
    private int _audioBuffer = Persistence.Layout.EditorLayout.DefaultAudioBufferFrames;
    private double _musicDockHeight = Persistence.Layout.EditorLayout.DefaultMusicDockHeight;

    /// <summary>Raised to show a music or ambience file opened in the content browser in the music editor.</summary>
    public event Action<string, MusicEditorViewModel>? MusicRequested;

    /// <summary>The arrangement's undo and redo steps, for its editor.</summary>
    public UndoHistory GetMusicHistory(string path)
    {
        return _content.GetHistory(path);
    }

    /// <summary>Forgets a music file whose editor closed, so undo there no longer opens it.</summary>
    public void CloseMusic(string path)
    {
        _openMusic.Remove(path);
        ForgetMusic(path);
    }

    /// <summary>Lets go of the preview's sound device as the editor closes.</summary>
    public void CloseSound()
    {
        if (_musicPreview is not null)
        {
            _musicPreview.Dispose();
            _musicPreview = null;
        }
    }

    /// <summary>Edits the music or ambience file in the music editor, its edits held unsaved like a flow graph's.</summary>
    private void OpenMusic(string path, bool restoring = false)
    {
        MusicDocument document;
        try
        {
            document = new MusicDocument(_content, path);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException || exception is UnauthorizedAccessException)
        {
            Viewport.Status = "Can't open " + path + ": " + exception.Message;
            return;
        }

        ContentFileFinder files = new ContentFileFinder(_content);
        string title = Path.GetFileNameWithoutExtension(path);
        JsonTypeInfo arrangementType = MusicFiles.Options.GetTypeInfo(typeof(MusicArrangement));
        JsonTypeInfo layerType = MusicFiles.Options.GetTypeInfo(typeof(MusicLayer));
        ClipCatalog catalog = new ClipCatalog(ReadClip);
        MusicEditorServices services = CreateMusicServices(files);
        UndoHistory history = GetMusicHistory(path);
        MusicEditorViewModel editor = new MusicEditorViewModel(path, title, document.Arrangement, arrangementType, layerType, document.Hold, catalog, services, files.Find, history);
        _openMusic.Add(path);
        bool follow = !restoring || ContentManager.PathComparer.Equals(Music?.Path, path);
        if (restoring && follow && Music is not null)
        {
            editor.DockOpen = Music.DockOpen;
        }

        MusicRequested?.Invoke(path, editor);
        if (follow)
        {
            Music = editor;
        }
    }

    /// <summary>An undo or a discard of an open music file shows the file as it is now.</summary>
    private void ReopenMusic(string fullPath)
    {
        foreach (string path in _openMusic)
        {
            if (IsPath(path, fullPath))
            {
                OpenMusic(path, true);
                return;
            }
        }
    }

    private void HandleDocumentsChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(DocumentTabs.Selected))
        {
            Focus = EditorFocus.Document;
            FollowMusicTab();
        }
    }

    /// <summary>The editor's one preview game, which the music editor and the content drawer listen through, opened when first asked for.</summary>
    private MusicPreview? GetSoundPreview()
    {
        if (_musicPreview is not null || _noMusicPreview)
        {
            return _musicPreview;
        }

        EditorScene scene = Viewport.Scene;
        GameSetup setup = scene.Code.CreateSetup();
        try
        {
            _musicPreview = new MusicPreview(setup, scene.BuiltContent, GetAudioBuffer());
        }
        catch (Exception exception) when (exception is InvalidOperationException || exception is IOException || exception is DllNotFoundException)
        {
            setup.Dispose();
            _noMusicPreview = true;
            Viewport.Warn("The music can't be heard: " + exception.Message);
        }

        return _musicPreview;
    }

    /// <summary>What the music editor asks of the editor: a preview over the project's content, the open scene's music areas, the project's sounds and mix, and importing.</summary>
    private MusicEditorServices CreateMusicServices(ContentFileFinder files)
    {
        MusicEditorServices services = new MusicEditorServices
        {
            Preview = GetSoundPreview,
            BufferFrames = GetAudioBuffer,
            SetBufferFrames = SetAudioBuffer,
            DockHeight = GetMusicDockHeight,
            SetDockHeight = SetMusicDockHeight,
            Areas = FindMusicAreas,
            Level = FindLevel,
            Scripts = () => FindMusicScripts(files),
            Sounds = () => files.Find(new string[] { ".wav", ".ogg", ".slsound" }),
            Cues = () => files.Find(new string[] { MusicArrangement.Extension }),
            Import = ImportSounds,
            Mix = ReadMix,
            OpenMix = OpenMix,
            Open = OpenContentFile,
            Reveal = path => Assets.Reveal(path),
            Delete = Assets.DeleteFile,
            ReadFile = ReadContent,
            WriteFile = _content.Write,
            Tags = TagCatalog.Current,
        };
        return services;
    }

    /// <summary>A content file as it is now, its unsaved edits or the file on disk; null when there is none.</summary>
    private byte[]? ReadContent(string path)
    {
        string fullPath = _content.GetFullPath(path);
        if (!_content.IsUnsaved(path) && !File.Exists(fullPath))
        {
            return null;
        }

        try
        {
            return _content.Read(path);
        }
        catch (IOException)
        {
            return null;
        }
    }

    private int GetAudioBuffer()
    {
        if (_layout is not null)
        {
            return _layout.AudioBufferFrames;
        }

        return _audioBuffer;
    }

    private double GetMusicDockHeight()
    {
        if (_layout is not null)
        {
            return _layout.MusicDockHeight;
        }

        return _musicDockHeight;
    }

    private void SetMusicDockHeight(double height)
    {
        _musicDockHeight = height;
        if (_layout is not null)
        {
            _layout.MusicDockHeight = height;
        }
    }

    private void SetAudioBuffer(int frames)
    {
        _audioBuffer = frames;
        if (_layout is not null)
        {
            _layout.AudioBufferFrames = frames;
        }

        _musicPreview?.SetBuffer(frames);
    }

    /// <summary>The music areas of the open scene and the tag each asks for.</summary>
    private IReadOnlyList<MusicAreaAsks> FindMusicAreas()
    {
        List<MusicAreaAsks> found = new List<MusicAreaAsks>();
        EditorScene scene = Viewport.Scene;
        string level = FindLevel() ?? string.Empty;
        foreach (Entity area in ListenerAreas.FindAreas(scene))
        {
            string name = area.Name.Length > 0 ? area.Name : "Music area";
            string[] asks = new string[] { ListenerAreas.GetAsk(area) };
            found.Add(new MusicAreaAsks(name, level, asks));
        }

        return found;
    }

    /// <summary>The name of the level open in the viewport, or null when none is.</summary>
    private string? FindLevel()
    {
        string? path = Viewport.Scene.ScenePath;
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        return Path.GetFileNameWithoutExtension(path);
    }

    /// <summary>The project's flows that ask the music for tags.</summary>
    private List<MusicScriptAsks> FindMusicScripts(ContentFileFinder files)
    {
        List<MusicScriptAsks> found = new List<MusicScriptAsks>();
        foreach (string path in files.Find(new string[] { ".slflow" }))
        {
            byte[]? bytes = ReadContent(path);
            if (bytes is null)
            {
                continue;
            }

            MusicScriptAsks? asks = MusicScripts.Read(path, bytes);
            if (asks is not null)
            {
                found.Add(asks);
            }
        }

        return found;
    }

    /// <summary>Copies sound files into the project's Content under Music and returns their content paths.</summary>
    private IReadOnlyList<string> ImportSounds(IReadOnlyList<string> files)
    {
        List<string> imported = new List<string>();
        _content.CreateFolder("Music");
        foreach (string file in files)
        {
            string name = Path.GetFileName(file);
            string target = "Music/" + name;
            byte[] bytes = File.ReadAllBytes(file);
            _content.Write(target, bytes);
            imported.Add(target);
        }

        Assets.Refresh();
        return imported;
    }

    /// <summary>The project's mix states, as its mix file holds them or the defaults every game has.</summary>
    private MixSet ReadMix()
    {
        byte[]? bytes = ReadContent(MixSet.Path);
        if (bytes is null)
        {
            return MixSet.Default();
        }

        try
        {
            return MusicFiles.ReadMix(bytes);
        }
        catch (InvalidDataException)
        {
            return MixSet.Default();
        }
    }

    /// <summary>Shows the project's mix file, making it first when the project has none.</summary>
    private void OpenMix()
    {
        string full = _content.GetFullPath(MixSet.Path);
        if (!File.Exists(full) && !_content.IsUnsaved(MixSet.Path))
        {
            _content.CreateFolder("Audio");
            byte[] made = MusicFiles.WriteMix(MixSet.Default());
            _content.Write(MixSet.Path, made);
            Assets.Refresh();
        }

        OpenContentFile(MixSet.Path);
    }

    /// <summary>A sound file's length and picture, read through the preview.</summary>
    private ClipInfo? ReadClip(string file)
    {
        MusicPreview? preview = GetSoundPreview();
        if (preview is null)
        {
            return null;
        }

        SoundClip? clip = preview.FindClip(file);
        if (clip is null || clip.IsDisposed)
        {
            return null;
        }

        ReadOnlySpan<float> samples = clip.Samples.AsSpan();
        return ClipCatalog.Measure(samples, clip.Channels, AudioFormat.SampleRate);
    }
}
