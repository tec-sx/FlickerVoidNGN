using System.Diagnostics;

using Arch.Core;
using Arch.System;

using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Debugging;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Events;
using FlickerVoid.EngineLegacy.Runtime.Jobs;
using FlickerVoid.EngineLegacy.Runtime.Localization;
using FlickerVoid.EngineLegacy.Runtime.Saves;
using FlickerVoid.EngineLegacy.Runtime.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Settings;
using FlickerVoid.EngineLegacy.Runtime.Services;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Runtime.Loop;

/// <summary>The running game: its entity world, services and systems, which the game loop advances in fixed steps and frames.</summary>
public sealed partial class Game : IDisposable
{
    private readonly ILogger _logger;
    private readonly HashSet<Tag> _pauses = [];
    private readonly List<Action> _deferred = [];
    private Jobs.Jobs? _jobs;
    private bool _initialized;

    /// <summary>Creates the world and registers it, the logger factory, the scene spawner (with the transform, saveable, greybox and traveller components), the debug console, the text localizer, the events, the facts, the world clock and the transform hierarchy as services, and saves the transforms, the random source and the clock.</summary>
    public Game(ILoggerFactory loggerFactory)
    {
        LoggerFactory = loggerFactory;
        _logger = LoggerFactory.CreateLogger<Game>();
        World = World.Create();
        SaveStates = new SaveStates(World, Data);
        Clock = new WorldClock(Facts);

        Services.AddService(LoggerFactory);
        Services.AddService(World);

        Spawner.Register("transform", RuntimeJsonContext.Default.Transform);
        Spawner.Register("saveable", RuntimeJsonContext.Default.Saveable);
        Spawner.Register("greybox", RuntimeJsonContext.Default.Greybox);
        Spawner.Register("traveller", RuntimeJsonContext.Default.Traveller);
        SaveStates.AddComponent("transform", RuntimeJsonContext.Default.Transform);
        SaveStates.AddGlobal("random", SaveRandom, RestoreRandom);
        SaveStates.AddGlobal("clock", SaveClock, RestoreClock);
        Services.AddService(Spawner);
        Schemas.Add("scene", Spawner.GetSchema);
        Schemas.Add("entity", Spawner.GetTemplateSchema);
        Data.AddResolver(GameplayJsonContext.Default);
        Data.AddResolver(SavesJsonContext.Default);
        Data.RegisterDerived<Condition, FactCondition>("fact");
        Data.RegisterDerived<Condition, GroupCondition>("group");
        Data.RegisterDerived<Effect, FactEffect>("fact");
        Schemas.Add("data", Data.GetAssetSchema);
        Schemas.Add("table", Data.GetTableSchema);
        Schemas.Add(SettingsFile.SchemaName, () => SettingsFile.CreateSchema(DebugConsole));
        Schemas.AddFile(StringTable.SchemaName, StringTable.Extension, static () => RuntimeJsonContext.Default.StringTable);
        DebugConsole.Add(Localization.Culture);
        Services.AddService(DebugConsole);
        Services.AddService(Localization);
        Services.AddService(Events);
        Services.AddService(Facts);
        Services.AddService(Clock);
        Services.AddService(Hierarchy);
        Services.AddService(Smoothing);

        Loop.FixedUpdate += HandleFixedUpdate;
        Loop.Update += HandleUpdate;
    }

    public ILoggerFactory LoggerFactory { get; }

    public World World { get; }

    public IServiceRegistry Services { get; } = new ServiceRegistry();

    /// <summary>The schemas of the game's text content; modules add the file kinds they read.</summary>
    public ContentSchemas Schemas { get; } = new();

    /// <summary>The types data asset and table files hold; modules register theirs, with the source-generated contexts that read them.</summary>
    public DataTypes Data { get; } = new();

    /// <summary>Spawns scene files into the world; modules register their components on it.</summary>
    public ISceneSpawner Spawner { get; } = new SceneSpawner();

    /// <summary>What saves keep of each saveable entity; modules add the state they need back.</summary>
    public SaveStates SaveStates { get; }

    /// <summary>Starts and stops entities; systems add their components' hooks to it. It is the spawner's, so scenes start what they spawn.</summary>
    public EntityLifecycle Lifecycle => Spawner.Lifecycle;

    /// <summary>The game's facts, the saved state rules read and effects change.</summary>
    public IFactDatabase Facts { get; } = new FactDatabase(new FactSettings());

    /// <summary>Events systems send and handle, dispatched after each group of systems runs.</summary>
    public EventBus Events { get; } = new();

    /// <summary>Debugging commands and variables; modules add theirs to it.</summary>
    public IDebugConsole DebugConsole { get; } = new DebugConsole();

    /// <summary>Shows texts in the chosen culture; they show as written until <see cref="TextLocalizer.Load"/> reads the content's string tables.</summary>
    public TextLocalizer Localization { get; } = new();

    /// <summary>Moves nested entities with their parents after each fixed step and before each frame.</summary>
    public TransformHierarchy Hierarchy { get; } = new();

    /// <summary>Where the frames' time goes, for the debug interface.</summary>
    public FrameTimes Times { get; } = new();

    /// <summary>Draws what the fixed steps move between their last two steps, so it moves on every frame.</summary>
    public MotionSmoothing Smoothing { get; } = new();

    public GameLoop Loop { get; } = new();

    /// <summary>The worker threads systems spread their work over, started the first time a system asks for them (all cores but two).</summary>
    public IJobs Jobs => _jobs ??= new Jobs.Jobs(Runtime.Jobs.Jobs.DefaultWorkerCount(Environment.ProcessorCount));

    /// <summary>The game's one source of chance, saved with it; modules roll from it unless a test gives them a random of its own.</summary>
    public GameRandom Random { get; } = new();

    /// <summary>The world's day and hour, which pass with the fixed steps at the clock's speed and are saved with the game.</summary>
    public WorldClock Clock { get; }

    /// <summary>Systems run once per fixed step: simulation, physics and gameplay rules that must not depend on the frame rate.</summary>
    public Group<GameTime> FixedSystems { get; } = new("Fixed");

    /// <summary>Systems run once per frame, after the frame's fixed steps: input, animation, presentation.</summary>
    public Group<GameTime> FrameSystems { get; } = new("Frame");

    /// <summary>Whether anything holds the game paused.</summary>
    public bool IsPaused => _pauses.Count > 0;

    /// <summary>
    /// Holds the game paused for a reason, such as the hub being open, until every reason held is resumed: fixed systems stop, and frames
    /// go on marked paused, so the interface still runs. Each reason held shows as an app fact (<c>App.Pause.Hub</c>).
    /// </summary>
    public void Pause(Tag reason)
    {
        _pauses.Add(reason);
        Loop.Paused = true;
        AppFacts.Hold(Facts, reason, held: true);
    }

    public void Resume(Tag reason)
    {
        _pauses.Remove(reason);
        Loop.Paused = _pauses.Count > 0;
        AppFacts.Hold(Facts, reason, held: false);
    }

    /// <summary>Runs the action before the next tick advances the game, outside every system, such as travel, which replaces entities systems use.</summary>
    public void Defer(Action action)
    {
        _deferred.Add(action);
    }

    /// <summary>Advances the game by the real time since the last tick, after the actions deferred to it; the first tick initializes the systems.</summary>
    public void Tick(TimeSpan elapsed)
    {
        if (!_initialized)
        {
            FixedSystems.Initialize();
            FrameSystems.Initialize();
            _initialized = true;
        }

        RunDeferred();
        if (elapsed > Loop.MaxElapsed)
        {
            LogFrameClamped(elapsed.TotalMilliseconds, Loop.MaxElapsed.TotalMilliseconds);
        }

        Loop.Advance(elapsed);
        Times.EndFrame();
    }

    public void Dispose()
    {
        Loop.FixedUpdate -= HandleFixedUpdate;
        Loop.Update -= HandleUpdate;
        Lifecycle.StopAll(World);
        FrameSystems.Dispose();
        FixedSystems.Dispose();
        _jobs?.Dispose();
        World.Destroy(World);
    }

    /// <summary>Runs the deferred actions in order; those they defer in turn wait for the next tick.</summary>
    private void RunDeferred()
    {
        if (_deferred.Count == 0)
        {
            return;
        }

        Action[] actions = [.. _deferred];
        _deferred.Clear();
        foreach (Action action in actions)
        {
            action();
        }
    }

    private SavedRandom SaveRandom() => new() { State = Random.State };

    private void RestoreRandom(SavedRandom saved)
    {
        Random.State = saved.State;
    }

    /// <summary>The clock's time, or nothing while it stands where every game starts, so games that never move it save as before.</summary>
    private SavedClock? SaveClock()
    {
        if (Clock.Day == 0 && Clock.Hour == 0)
        {
            return null;
        }

        return new SavedClock { Day = Clock.Day, Hour = Clock.Hour };
    }

    private void RestoreClock(SavedClock saved)
    {
        Clock.Set(saved.Day, saved.Hour);
    }

    private void Run(Group<GameTime> systems, GameTime time)
    {
        systems.BeforeUpdate(in time);
        systems.Update(in time);
        systems.AfterUpdate(in time);
        Events.Dispatch();
    }

    private void HandleFixedUpdate(GameTime time)
    {
        long start = Stopwatch.GetTimestamp();
        Smoothing.Restore(World);
        Clock.Tick(time.Elapsed);
        Run(FixedSystems, time);
        Hierarchy.Update(World);
        Smoothing.Capture(World);
        TimeSpan elapsed = Stopwatch.GetElapsedTime(start);
        Times.AddStep(elapsed.TotalMilliseconds);
    }

    private void HandleUpdate(GameTime time)
    {
        long start = Stopwatch.GetTimestamp();
        Smoothing.Show(World, Loop.Interpolation);
        Hierarchy.Update(World);
        Run(FrameSystems, time);
        TimeSpan elapsed = Stopwatch.GetElapsedTime(start);
        Times.AddSystems(elapsed.TotalMilliseconds);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A frame took {Milliseconds:F0} ms; the game advanced {MaxMilliseconds:F0} ms.")]
    private partial void LogFrameClamped(double milliseconds, double maxMilliseconds);
}

