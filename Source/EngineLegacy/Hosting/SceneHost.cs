using Arch.Core;

using FlickerVoid.EngineLegacy.Animation;
using FlickerVoid.EngineLegacy.Audio.Devices;
using FlickerVoid.EngineLegacy.Audio.Sounds;
using FlickerVoid.EngineLegacy.Flow;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;
using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Platform.Windowing;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Moods;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Saves;
using FlickerVoid.EngineLegacy.Runtime.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Settings;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Hosting;

/// <summary>
/// Runs a game in a window: a Vulkan device, a game with rendering and animation, its built content (reloaded when it changes) and its settings
/// (<see cref="SettingsFile.FileName"/>, read as it starts with the player's over them, <see cref="UserSettings"/>, so the renderer
/// follows the <see cref="RenderingSettings"/>, DLSS Quality where the GPU has it unless they say otherwise, and the window its
/// <see cref="WindowSettings"/>), the options' scene and lighting mood, and a <see cref="SceneRenderSystem"/> that draws after every
/// other frame system and takes the pictures kept beside the saves (<see cref="SavePictures"/>). When the game added audio, its mixer
/// plays through the default output device.
/// </summary>
public sealed partial class SceneHost : IDisposable
{
    private static readonly QueryDescription Cameras = new QueryDescription().WithAll<Camera>();

    private readonly HostOptions _options;
    private readonly ILogger<SceneHost> _logger;
    private SdlAudioDevice? _audioDevice;
    private SavePictures? _savePictures;
    private bool _disposed;

    /// <summary>Creates the device, game and window; add modules and frame systems, then <see cref="Run"/>.</summary>
    public SceneHost(HostOptions options, ILoggerFactory loggerFactory, string title)
    {
        _options = options;
        _logger = loggerFactory.CreateLogger<SceneHost>();
        Content = new ContentManager(options.ContentFolder);
        GraphicsFeatures features = GraphicsFeatures.RayQueries | GraphicsFeatures.Dlss | GraphicsFeatures.RayReconstruction;
        GraphicsDeviceOptions deviceOptions = new() { Validation = options.Validation, Features = features };
        Device = new VulkanGraphicsDevice(deviceOptions, loggerFactory);
        Game = new Game(loggerFactory);
        Game.Services.AddService<IContentManager>(Content);
        Game.Localization.Load(Content);
        Game.AddRendering();
        Game.AddAnimation();
        Window = new GameWindow(Game, title, 1280, 720);
        Game.AddInput();
        Input = Game.AddInputActions(Window.Input);
        ILogger<SceneLoader> sceneLogger = loggerFactory.CreateLogger<SceneLoader>();
        Scenes = new SceneLoader(Game.Spawner, Content, Game.World, sceneLogger);
        Game.Services.AddService(Scenes.Templates);
        Data = new DataAssets(Content, Game.Data);
        Game.Services.AddService(Data);
        Game.AddFlow();
        Flows = new FlowGraphs(Content, Game.Data);
        Game.Services.AddService(Flows);
        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string gameFolder = Path.Combine(localData, "FlickerVoid", title);
        string saveFolder = options.SaveFolder ?? Path.Combine(gameFolder, "Saves");
        string playerSettings = Path.Combine(gameFolder, SettingsFile.FileName);
        UserSettings = new UserSettings(Game.DebugConsole, playerSettings);
        Game.Services.AddService(UserSettings);
        string playerBindings = Path.Combine(gameFolder, UserBindings.FileName);
        Bindings = new UserBindings(Input, Game.Data, playerBindings);
        Game.Services.AddService(Bindings);
        SaveSettings saveSettings = new() { Folder = saveFolder };
        Saves = Game.AddSaves(saveSettings);
        Travel = Game.AddSceneTravel(Scenes);
        ContentWatcher watcher = new(Content, Game.Schemas);
        Game.FrameSystems.Add(watcher);
        Moods = Game.AddMoods(Content);
        Moods.SceneMoodPath = options.Mood;
    }

    public IGraphicsDevice Device { get; }

    public Game Game { get; }

    public GameWindow Window { get; }

    public ContentManager Content { get; }

    public SceneLoader Scenes { get; }

    /// <summary>Reads the game's data asset and table files.</summary>
    public DataAssets Data { get; }

    /// <summary>The input actions systems read, from the map the game sets.</summary>
    public InputActions Input { get; }

    /// <summary>Reads the game's flow graphs and starts runs of them.</summary>
    public FlowGraphs Flows { get; }

    /// <summary>Writes the game to save slots and reads it back.</summary>
    public SaveSystem Saves { get; }

    /// <summary>The player's settings, read over the project's as the host starts; whoever changes a setting for the player saves them.</summary>
    public UserSettings UserSettings { get; }

    /// <summary>
    /// The player's key bindings: <see cref="UseInputMap"/> gives the input actions the game's map with them in place; whoever binds a
    /// key for the player saves them.
    /// </summary>
    public UserBindings Bindings { get; }

    /// <summary>Moves the game from scene to scene; <see cref="Start"/> travels to the options' scene.</summary>
    public SceneTravel Travel { get; }

    /// <summary>
    /// Keeps the mood the renderer draws with each frame: the scene's environment and mood (the options' mood file in place of
    /// the one the scene names), the story's and the live shot's over them.
    /// </summary>
    public MoodSystem Moods { get; }

    /// <summary>The render system, once <see cref="Start"/> has created it.</summary>
    public SceneRenderSystem? Renderer { get; private set; }

    /// <summary>
    /// Travels to the options' scene, starts play (activating its entities) and creates the renderer, with an overlay when <paramref name="createOverlay"/> makes one;
    /// <see cref="Run"/> calls it when nothing has.
    /// </summary>
    public SceneRenderSystem Start(Func<PixelFormat, SceneRenderer, IFrameOverlay?>? createOverlay = null)
    {
        if (Renderer is not null)
        {
            throw new InvalidOperationException("The host has already started.");
        }

        if (_options.Scene is { } scene)
        {
            Travel.Travel(scene);
        }

        Game.Lifecycle.Play(Game.World);

        GameTime beforeTheFirstFrame = default;
        Moods.Update(in beforeTheFirstFrame);

        LoadSettings();
        OpenAudioDevice();
        createOverlay ??= static (_, _) => null;
        SceneRenderSystem renderer = new(Window, Device, Game.World, CreateRenderer, _options.FrameLimit, createOverlay) { MoodSource = () => Moods.Current, Times = Game.Times };
        RenderingSettings settings = Game.Services.GetService<RenderingSettings>()!;
        renderer.VSync = settings.VSync.Value;
        settings.VSync.Changed += value => renderer.VSync = value;
        if (_options.ReportsReady)
        {
            renderer.FirstFramePresented += ReportReady;
        }

        // A scene with no camera is a menu's, such as a title, when an overlay draws over it; with none the window stays empty.
        int cameras = Game.World.CountEntities(in Cameras);
        if (cameras == 0 && renderer.Overlay is null)
        {
            LogNoCamera(_options.Scene ?? "The world");
        }

        ILogger<SavePictures> picturesLogger = Game.LoggerFactory.CreateLogger<SavePictures>();
        _savePictures = new SavePictures(Saves, renderer, picturesLogger);
        Renderer = renderer;
        return renderer;
    }

    /// <summary>Adds the renderer after the frame systems added so far and runs the game until the window closes.</summary>
    public void Run()
    {
        SceneRenderSystem renderer = Renderer ?? Start();
        Game.FrameSystems.Add(renderer);
        Window.Run();
    }

    private static void ReportReady()
    {
        Console.Out.WriteLine(HostOptions.ReadyLine);
        Console.Out.Flush();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Renderer?.Dispose();
        _savePictures?.Dispose();
        _audioDevice?.Dispose();
        Scenes.Dispose();
        Data.Dispose();
        Window.Dispose();
        Game.Dispose();
        Device.Dispose();
    }

    /// <summary>Reads the game's input map and gives the input actions it with the player's bindings over it, logging what it skips.</summary>
    public void UseInputMap(string path)
    {
        InputMap map = Data.Load<InputMap>(path);
        IReadOnlyList<string> problems = Bindings.Load(map);
        foreach (string problem in problems)
        {
            LogSettingsProblem(Bindings.Path, problem);
        }
    }

    /// <summary>Reads the project's settings, then the player's over them.</summary>
    private void LoadSettings()
    {
        string path = Path.Combine(_options.ContentFolder, SettingsFile.FileName);
        IReadOnlyList<string> problems = SettingsFile.Load(path, Game.DebugConsole);
        foreach (string problem in problems)
        {
            LogSettingsProblem(path, problem);
        }

        IReadOnlyList<string> players = UserSettings.Load();
        foreach (string problem in players)
        {
            LogSettingsProblem(UserSettings.Path, problem);
        }
    }

    /// <summary>Plays the game's sound, when it added audio, through the default output device; a machine without one stays silent.</summary>
    private void OpenAudioDevice()
    {
        AudioSystem? audio = Game.Services.GetService<AudioSystem>();
        if (audio is null)
        {
            return;
        }

        _audioDevice = SdlAudioDevice.TryOpen(audio.Mixer, out string problem);
        if (_audioDevice is null)
        {
            LogNoAudioDevice(problem);
        }
    }

    private SceneRenderer CreateRenderer(PixelFormat format)
    {
        SceneRenderer renderer = new(Device, Content, format) { Mood = Moods.Current, Sky = true };
        SceneRendererSetup? setup = Game.Services.GetService<SceneRendererSetup>();
        setup?.Apply(renderer);
        RenderingSettings settings = Game.Services.GetService<RenderingSettings>()!;
        settings.Apply(renderer);
        settings.Changed += () => settings.Apply(renderer);
        return renderer;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Path}: {Problem}")]
    private partial void LogSettingsProblem(string path, string problem);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No audio device could be opened, so the game is silent: {Problem}")]
    private partial void LogNoAudioDevice(string problem);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Scene} has no camera, so the window stays empty.")]
    private partial void LogNoCamera(string scene);
}
