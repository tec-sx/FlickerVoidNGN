using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Time;
using Straylight.Framework.Animation;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Audio;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Curves;
using Straylight.Framework.Debugging;
using Straylight.Framework.Direction;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Flow;
using Straylight.Framework.Graphics;
using Straylight.Framework.Graphics.Lights;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Input;
using Straylight.Framework.Navigation;
using Straylight.Framework.Physics;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;
using Straylight.Framework.Texts;
using Straylight.Framework.UI;
using Straylight.Framework.UI.Menus;

namespace Straylight.Framework;

/// <summary>
/// The whole Framework as one object, and the one place its parts are made and wired: the Engine first, then the root's parts, then
/// the modules, loaded in the order the game lists them and started once the tags are sealed. Its parts are fields set once, so
/// reaching one is a memory read. <see cref="RunFrame"/> calls the parts in a fixed order, with the modules' systems in six places
/// between them, and changes structure (saves, travel, destroyed rows) only at the frame's end. Pattern: Facade, Builder.
/// </summary>
public sealed class Game : IDisposable
{
    /// <summary>What a game in a window does while another is in front, a choice of <see cref="BackgroundType"/>.</summary>
    public const string BackgroundVariable = "game.Background";

    /// <summary>What the game is called and which version it is, as its project file says; empty without one.</summary>
    public readonly string Name;
    public readonly string Version;

    /// <summary>Whether the game plays from its first frame, as when it is run; in the editor it waits for Play.</summary>
    public readonly bool StartsPlaying;
    public readonly EngineCore Engine;
    public readonly EntityManager Entities;
    public readonly ComponentKinds Components;
    public readonly TransformManager Transforms;

    /// <summary>Rails laid on entities, for whatever rides one: a camera, a tram, a patrol.</summary>
    public readonly RailTable Rails;

    /// <summary>The volumes of the loaded entities: one shape each, given a meaning by the entity's other rows.</summary>
    public readonly VolumeShapes Volumes;
    public readonly EntityNames Names;
    public readonly TagRegistry Tags;
    public readonly RuleChanges RuleChanges;
    public readonly TagTable EntityTags;
    public readonly FactDatabase Facts;
    public readonly RuleTypes Rules;
    public readonly DefinitionLibrary Definitions;
    public readonly WorldClock Clock;
    public readonly RandomStreams Random;
    public readonly EventLists Events;

    /// <summary>What the systems draw over the world this frame, while a debug page shows it.</summary>
    public readonly DebugLines Lines = new DebugLines();
    public readonly TextManager Texts;
    public readonly SceneManager Scenes;
    public readonly FlowManager Flow;
    public readonly BehaviourManager Behaviour;
    public readonly PhysicsManager Physics;
    public readonly NavigationManager Navigation;
    public readonly AnimationManager Animation;

    /// <summary>What lights the world and clouds its air, kept whether or not the game draws.</summary>
    public readonly LightingManager Lighting;

    /// <summary>What the world looks like and the views that show it; null without presentation or without the Engine's Graphics.</summary>
    public readonly RenderManager? Graphics;

    /// <summary>The entities shaped by solids: drawn when the game draws, given bodies always.</summary>
    public readonly SolidTable Solids;

    /// <summary>The sounds and the mix the world is heard with; null without presentation or without the Engine's Sound.</summary>
    public readonly AudioManager? Audio;

    /// <summary>Cameras and their tools, sequences and the mood; null without presentation.</summary>
    public readonly DirectionManager? Direction;

    /// <summary>What the player means, from the devices; null without an interface or without the Engine's Input.</summary>
    public readonly ActionManager? Input;

    /// <summary>The interface's views, layers, HUD, markers, menus and stages; null without the actions.</summary>
    public readonly UIManager? UI;
    public readonly SaveManager Saves;
    public readonly ModuleList Modules;
    public readonly Frame Frame;
    public readonly PauseList Pauses;

    private readonly bool _ownsEngine;
    private readonly FolderSource? _savesFolder;
    private readonly Window? _window;
    private readonly ConfigVariable? _background;
    private readonly Tag _backgroundReason;
    private readonly ClockSection _clockSection;
    private readonly int _frameLimit;
    private readonly int _loadedModules;
    private Entity _player;
    private bool _playing;
    private int _stopped;
    private int _collectIn;
    private bool _wasPaused;
    private long _frames;
    private double _total;
    private int _handledDestroyed;
    private long _mark;
    private bool _disposed;

    private Game(GameOptions options)
    {
        Name = options.Name;
        Version = options.Version;
        StartsPlaying = options.StartPlaying;
        if (options.ExistingEngine is not null)
        {
            Engine = options.ExistingEngine;
        }
        else
        {
            Engine = EngineCore.Create(options.Engine);
            _ownsEngine = true;
        }

        try
        {
            if (Engine.Graphics is not null)
            {
                _window = Engine.Graphics.Window;
            }

            ResourceManager resources = Engine.Resources;
            Entities = new EntityManager();
            Components = new ComponentKinds();
            Transforms = new TransformManager();
            Names = new EntityNames(Entities);
            Tags = new TagRegistry(resources);
            if (options.TagsFile is not null)
            {
                Tags.Load(options.TagsFile);
            }

            RuleChanges = new RuleChanges();
            EntityTags = new TagTable(Tags, RuleChanges);
            Facts = new FactDatabase(Tags, RuleChanges);
            Clock = new WorldClock(RuleChanges);
            Rules = new RuleTypes(Tags, Clock);
            Rules.Log = Engine.Log.Category("Rules");
            Definitions = new DefinitionLibrary(resources);
            Rules.Definitions = Definitions;
            Random = new RandomStreams(Tags, ChooseSeed(options.Seed));
            Events = new EventLists();
            Texts = new TextManager(resources, Engine.Configuration);
            if (options.TextsFolder is not null)
            {
                Texts.LoadTables(options.TextsFolder);
            }

            Components.Register(new TransformKind(Transforms));
            Components.Register(new TagKind(EntityTags, Tags));
            Components.Register(new PlayerKind(this));
            Volumes = new VolumeShapes();
            Components.Register(new VolumeShapeKind(Volumes));
            Rails = new RailTable(Transforms);
            Components.Register(new RailKind(Rails));
            Scenes = new SceneManager(Entities, Names, Transforms, Components, Tags, EntityTags, RuleChanges, resources, Engine.Threads, Engine.Log.Category("Scenes"));
            Flow = new FlowManager(Tags, Rules, Facts, EntityTags, RuleChanges, Entities, Names, resources, Engine.Log.Category("Flow"));
            Behaviour = new BehaviourManager(Tags, Rules, Facts, EntityTags, Entities, Names, resources, Engine.Log.Category("Behaviour"));
            Physics = new PhysicsManager(Transforms, Names, Components, Volumes, Tags, EntityTags, Engine.Threads, Engine.Log.Category("Physics"));
            Navigation = new NavigationManager(Transforms, Components, Behaviour.Tasks, Tags, Physics, Engine.Threads, options.Navigation, Engine.Log.Category("Navigation"));
            Animation = new AnimationManager(Entities, Transforms, Names, Components, Behaviour.Tasks, Tags, EntityTags, Facts, Rules, Navigation, resources, Engine.Threads, Engine.Log.Category("Animation"));
            bool draws = options.Presentation && Engine.Graphics is not null;
            ResourceManager? pictures = null;
            if (draws)
            {
                pictures = resources;
            }

            Lighting = new LightingManager(Entities, Transforms, Components, Volumes, pictures);
            if (draws)
            {
                Graphics = new RenderManager(Entities, Transforms, Components, Volumes, Animation, Lighting, Engine.Graphics!, resources, in options.MainView, Engine.Log.Category("Render"));
            }
            else
            {
                RenderManager.LeaveOutKinds(Components);
            }

            MeshTable? meshes = null;
            if (Graphics is not null)
            {
                meshes = Engine.Graphics!.Meshes;
            }

            Solids = new SolidTable(Transforms, Components, Physics, Graphics, meshes, resources, Engine.Log.Category("Solids"));

            if (options.Presentation && Engine.Sound is not null)
            {
                Audio = new AudioManager(Entities, Transforms, Components, Tags, Rules, Physics, Engine.Sound, resources, Random.Seed, Engine.Log.Category("Audio"));
            }
            else
            {
                AudioManager.LeaveOut(Components, Rules);
            }

            if (options.Presentation)
            {
                Direction = new DirectionManager(Transforms, Names, Components, Tags, Rules, Rails, Physics, Graphics, resources, Engine.Log.Category("Direction"));
            }
            else
            {
                DirectionManager.LeaveOut(Components, Rules);
            }

            if (options.Interface && Engine.Input is not null)
            {
                Input = new ActionManager(Engine.Input, Tags, EntityTags, Texts, Physics, Direction, resources, options.UserBindingsFile, Engine.Log.Category("Input"));
                Input.Pointer.SetScreen(options.MainView.Width, options.MainView.Height);
                if (options.InputMap is not null)
                {
                    Input.LoadMap(options.InputMap);
                }

                UI = new UIManager(Graphics, Engine.Graphics, Input, Engine.Input, Entities, Scenes, Components, Transforms, Animation, Lighting, Direction, Texts, resources, Engine.Configuration, Engine.Log.Category("UI"));

                // Known from the start, as modules show less of themselves then.
                UI.Preview.IsOn = options.View is not null;
                UI.Preview.HasBackdrop = options.StartScene is null;
            }
            else
            {
                UIManager.LeaveOut(Components);
            }

            Saves = new SaveManager(ChooseSavesFolder(options, out _savesFolder), Tags, Engine.Log.Category("Saves"));
            if (_window is not null && options.Saves is null && options.SavesFolder is null)
            {
                Engine.Log.Category("Saves").Write(LogLevel.Warning, "No folder for saves was given, so they are kept in memory and gone as the game closes; name one in GameOptions.SavesFolder.");
            }

            _clockSection = new ClockSection(Clock);
            Saves.Register(new SceneSection(Scenes));
            Saves.Register(new FactSection(Facts));
            Saves.Register(_clockSection);
            Saves.Register(new RandomSection(Random));
            Saves.Register(new FlowSection(Flow));
            Saves.Register(new BehaviourSection(Behaviour));
            if (Direction is not null)
            {
                Saves.Register(Direction.Section);
            }

            if (Graphics is not null)
            {
                Saves.Register(new PictureSection(Graphics.MainView.Renderer));
            }

            Frame = new Frame();
            Pauses = new PauseList();
            _backgroundReason = Tags.Declare("Pause.Background");
            if (_window is not null)
            {
                _background = Engine.Configuration.FindVariable(BackgroundVariable);
                if (_background is null)
                {
                    _background = ConfigVariable.CreateChoice(BackgroundVariable, "What the game does while its window is not in front: PlaysOn, Silent or Paused.", BackgroundType.PlaysOn);
                    Engine.Configuration.Add(_background);
                }
            }

            _frameLimit = options.FrameLimit;
            Modules = new ModuleList((GameModule[])options.Modules.Clone());
            ReadOnlySpan<GameModule> modules = Modules.All;
            for (int i = 0; i < modules.Length; i++)
            {
                modules[i].Load(this);
                _loadedModules = i + 1;
            }

            if (options.DataFolder is not null)
            {
                Definitions.LoadFolder(options.DataFolder);
                LogCategory data = Engine.Log.Category("Data");
                IReadOnlyList<string> problems = Definitions.Problems;
                for (int i = 0; i < problems.Count; i++)
                {
                    data.Write(LogLevel.Warning, problems[i]);
                }
            }

            Tags.Seal();
            for (int i = 0; i < modules.Length; i++)
            {
                modules[i].Start(this);
            }

            if (options.View is not null && UI is not null)
            {
                UI.Preview.Open(options.View);
            }

            if (options.StartScene is not null)
            {
                Scenes.Load(options.StartScene);
            }

            if (options.Mood is not null && Direction is not null)
            {
                Direction.TopMood = options.Mood;
            }

            _clockSection.CaptureStart();
            if (StartsPlaying)
            {
                Play();
            }
        }
        catch
        {
            DisposeParts();
            throw;
        }
    }

    /// <summary>False while the game is edited: looks are attached and drawn, nothing is simulated.</summary>
    public bool IsPlaying
    {
        get
        {
            return _playing;
        }
    }

    /// <summary>
    /// Whom the player plays, as the scene's <c>player</c> says or the game sets: whose offers and actions the input drives, whom rules with
    /// no one else to ask are asked about, where maps are read from. None while there is nobody.
    /// </summary>
    public Entity Player
    {
        get
        {
            return _player;
        }

        set
        {
            if (_player != value)
            {
                _player = value;
                RuleChanges.Move();
            }
        }
    }

    /// <summary>The Engine first, then the root's parts, then the modules, then the first scene.</summary>
    public static Game Create(GameOptions options)
    {
        return new Game(options);
    }

    /// <summary>The scenes' kinds activate their rows, and the simulation runs from the next frame.</summary>
    public void Play()
    {
        if (_playing)
        {
            return;
        }

        _playing = true;
        Scenes.Play();
    }

    public void Stop()
    {
        if (!_playing)
        {
            return;
        }

        Scenes.Stop();
        _playing = false;
        Engine.Memory.ReleaseCollector();
    }

    /// <summary>
    /// One whole frame, from the Engine's start of a frame to its end. False, with no frame run, once exit was asked, the frames
    /// asked for ran, or the window closed.
    /// </summary>
    public bool RunFrame()
    {
        if (_frameLimit > 0 && _frames >= _frameLimit)
        {
            Engine.RequestExit();
        }

        if (!Engine.BeginFrame())
        {
            return false;
        }

        Frame.Profile.Clear();
        Lines.Clear();
        _mark = TimeManager.GetTimestamp();
        float unscaled = Engine.Time.ElapsedSeconds;
        if (_window is not null)
        {
            FollowWindow(_window);
        }

        bool simulating = _playing && !Pauses.IsPaused;
        float seconds = 0;
        if (simulating)
        {
            seconds = unscaled;
        }

        _total += seconds;
        _frames++;
        FrameTime time = new FrameTime(seconds, unscaled, _total, _frames);
        if (Input is not null)
        {
            UI!.ReadDevices();
            Input.Update(unscaled);
            Mark("Input");
        }

        FollowLoads();
        RunSystems(FramePhaseType.Logic, in time);
        Facts.Update();
        EntityTags.Update();
        Mark("Rules");
        if (simulating)
        {
            Flow.Update(seconds);
            Clock.Update(seconds);
        }

        Mark("Flow");
        if (simulating)
        {
            Behaviour.Update(seconds);
        }

        Mark("Behaviour");
        if (simulating)
        {
            Physics.Step(seconds);
        }

        Mark("Physics");
        if (simulating)
        {
            Navigation.Update(seconds);
        }

        Mark("Navigation");
        RunSystems(FramePhaseType.Simulated, in time);
        Animation.Update(seconds, unscaled);
        Mark("Animation");
        Transforms.UpdateWorld();
        Mark("Transforms");
        if (Direction is not null)
        {
            Direction.Update(seconds, simulating);
            Mark("Direction");
        }

        RunSystems(FramePhaseType.Animated, in time);
        RunSystems(FramePhaseType.Presentation, in time);
        RunSystems(FramePhaseType.Interface, in time);
        EndFrame(seconds, simulating);
        Mark("Frame end");

        // After the frame's end, so what a load, a travel or a destroy changed is presented, heard and drawn in the frame it happened.
        RunSystems(FramePhaseType.Settled, in time);
        RemoveDestroyed();
        if (Direction is not null)
        {
            Direction.Present(unscaled);
            Mark("Mood");
        }

        // After the picture, which the ears turn with, so a cut is heard in the frame it is seen.
        if (Audio is not null)
        {
            TurnEars(Audio);
            PlayTimelineSounds(Audio);
            Audio.Update(unscaled, simulating, _playing && Pauses.IsPaused);
            Mark("Audio");
        }

        if (UI is not null)
        {
            UI.Update(unscaled);
            HoldMenuPauses(UI.Menus);

            // A button's press may have unloaded the world, as New game does.
            RemoveDestroyed();
            Mark("UI");
        }

        if (Graphics is not null)
        {
            // The weather rests with a paused game; in the editor, where no game plays, it goes on.
            float weather = seconds;
            Graphics.Hero = _player;
            if (!_playing)
            {
                weather = unscaled;
                Graphics.Hero = Entity.None;
            }

            Graphics.Render(weather);
            Mark("Graphics");
        }
        else
        {
            Lighting.Update();
        }

        // After drawing, which reads the entities turned active or inactive in the frame.
        SweepEntities();
        Engine.EndFrame();
        if (_window is not null && _playing)
        {
            HoldCollector();
        }

        return true;
    }

    /// <summary>The next <see cref="RunFrame"/> answers false.</summary>
    public void RequestExit()
    {
        Engine.RequestExit();
    }

    /// <summary>The modules in the reverse of their load order, then the Engine if this game made it.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisposeParts();
    }

    // The pointer's look and whether typing is asked for are what the last frame ended with; behind another window the game does as the player chose.
    private void FollowWindow(Window window)
    {
        if (Input is not null)
        {
            WindowSize size = window.Size;
            Input.Pointer.SetScreen(size.Width, size.Height);
            window.Cursor = Input.Cursor;
            window.TakesText = Input.KeyboardCaptured;
        }

        BackgroundType chosen = BackgroundType.PlaysOn;
        if (!window.IsInFront)
        {
            chosen = (BackgroundType)_background!.Integer;
        }

        Pauses.Set(_backgroundReason, chosen == BackgroundType.Paused);
        if (Engine.Sound is not null)
        {
            Engine.Sound.IsMuted = chosen != BackgroundType.PlaysOn;
        }
    }

    // A system that throws is told of and left out until a scene is loaded; the systems after it and the frame go on.
    private void RunSystems(FramePhaseType phase, in FrameTime time)
    {
        ReadOnlySpan<GameSystem> systems = Frame.GetSystems(phase);
        bool paused = Pauses.IsPaused;
        int next = 0;
        while (next < systems.Length)
        {
            try
            {
                while (next < systems.Length)
                {
                    GameSystem system = systems[next];
                    next++;
                    bool runs = system.RunsWhileEditing;
                    if (_playing)
                    {
                        runs = !paused || system.RunsWhilePaused;
                    }

                    if (!runs || system.IsStopped)
                    {
                        continue;
                    }

                    system.Update(in time);
                    Mark(system.Name);
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                GameSystem system = systems[next - 1];
                system.IsStopped = true;
                _stopped++;
                string text = "The system '" + system.Name + "' threw and is stopped until a scene is loaded, in " + Saves.Scene + ".";
                Engine.Log.Category("Game").Write(LogLevel.Error, text, exception);
                Mark(system.Name);
            }
        }
    }

    // The systems that threw run again once a scene was loaded, which may have taken away what they threw at. The collector runs
    // a frame later, as in this one the ground is made again.
    private void FollowLoads()
    {
        bool loaded = false;
        ReadOnlySpan<SceneEvent> events = Scenes.Events;
        for (int i = 0; i < events.Length; i++)
        {
            loaded |= events[i].Type == SceneEventType.Loaded;
        }

        if (!loaded)
        {
            return;
        }

        _collectIn = 2;
        if (_stopped == 0)
        {
            return;
        }

        _stopped = 0;
        for (FramePhaseType phase = FramePhaseType.Logic; phase <= FramePhaseType.Settled; phase++)
        {
            ReadOnlySpan<GameSystem> systems = Frame.GetSystems(phase);
            for (int i = 0; i < systems.Length; i++)
            {
                systems[i].IsStopped = false;
            }
        }
    }

    // Structure changes here, where no system is in the middle of a table: what was destroyed leaves every table, then the save asked
    // for is written and the load laid back, then a travel is made; each may destroy, so the rows are taken out after each.
    private void EndFrame(float seconds, bool simulating)
    {
        if (simulating)
        {
            Saves.PlaySeconds += seconds;
        }

        Scene? main = Scenes.Main;
        if (main is not null)
        {
            Saves.Scene = main.Path;
        }

        RemoveDestroyed();
        Saves.Update();
        if (Saves.Events.Length > 0)
        {
            RuleChanges.Move();
        }

        RemoveDestroyed();
        Scenes.Update();
        RemoveDestroyed();
    }

    /// <summary>Unloads every scene at once, between frames.</summary>
    internal void ClearWorld()
    {
        Scenes.UnloadAll();
        RemoveDestroyed();
        SweepEntities();
    }

    private void SweepEntities()
    {
        Entities.Sweep();
        _handledDestroyed = 0;
    }

    /// <summary>Takes the entities destroyed since the last time out of every table, again while that destroys more, as a building's parts go with it.</summary>
    private void RemoveDestroyed()
    {
        while (Entities.Destroyed.Length != _handledDestroyed)
        {
            RemoveDestroyedOnce();
        }
    }

    private void RemoveDestroyedOnce()
    {
        ReadOnlySpan<Entity> all = Entities.Destroyed;
        ReadOnlySpan<Entity> destroyed = all.Slice(_handledDestroyed);
        _handledDestroyed = all.Length;
        Scenes.RemoveDestroyed(destroyed);
        Behaviour.RemoveDestroyed(destroyed);
        Navigation.RemoveDestroyed(destroyed);
        Animation.RemoveDestroyed(destroyed);
        Lighting.RemoveDestroyed(destroyed);
        if (Graphics is not null)
        {
            Graphics.RemoveDestroyed(destroyed);
        }

        if (UI is not null)
        {
            UI.RemoveDestroyed(destroyed);
        }

        ReadOnlySpan<ComponentKind> kinds = Components.All;
        for (int i = 0; i < kinds.Length; i++)
        {
            kinds[i].RemoveDestroyed(destroyed);
        }

        Names.RemoveDestroyed(destroyed);
        RuleChanges.Move();
    }

    /// <summary>Holds the game paused for each reason an open menu holds, and lets a reason go once no open menu holds it.</summary>
    private void HoldMenuPauses(MenuStack menus)
    {
        ReadOnlySpan<MenuEvent> events = menus.Events;
        for (int i = 0; i < events.Length; i++)
        {
            Tag reason = events[i].Menu.PauseReason;
            if (!reason.IsNone)
            {
                bool paused = menus.IsPausing(reason);
                Pauses.Set(reason, paused);
            }
        }
    }

    // While a game in a window plays the collector is held off, and it runs where its pause is not seen: after a load or a travel,
    // and as the game is paused.
    private void HoldCollector()
    {
        bool paused = Pauses.IsPaused;
        if (paused && !_wasPaused)
        {
            _collectIn = 1;
        }

        _wasPaused = paused;
        if (_collectIn == 0)
        {
            return;
        }

        _collectIn--;
        if (_collectIn == 0)
        {
            Engine.Memory.HoldCollector();
        }
    }

    private void Mark(string name)
    {
        long now = TimeManager.GetTimestamp();
        Frame.Profile.Add(name, TimeManager.GetMilliseconds(_mark, now));
        _mark = now;
    }

    private void TurnEars(AudioManager audio)
    {
        CameraSetup picture = default;
        if (Graphics is not null)
        {
            picture = Graphics.MainView.Camera;
        }
        else if (Direction is not null)
        {
            picture = Direction.Picture;
        }

        // With no camera shown and nothing drawn the ears stay turned as they were.
        Vector3 position = audio.ListenerPosition;
        Quaternion turn = audio.ListenerRotation;
        if (picture.IsWhole)
        {
            position = picture.Position;
            Quaternion view = Quaternion.CreateFromRotationMatrix(picture.View);
            turn = Quaternion.Conjugate(view);
        }

        audio.SetPicture(position, turn);
    }

    /// <summary>Plays the sounds the timelines asked for this frame: Audio does not know Animation, so the game passes them on.</summary>
    private void PlayTimelineSounds(AudioManager audio)
    {
        ReadOnlySpan<AnimationSound> sounds = Animation.Timelines.Sounds;
        for (int i = 0; i < sounds.Length; i++)
        {
            ref readonly AnimationSound asked = ref sounds[i];
            SoundDefinition? sound = audio.Library.FindSound(asked.Sound);
            if (sound is not null)
            {
                audio.Play(sound, asked.Entity, asked.Delay);
            }
        }
    }

    private void DisposeParts()
    {
        if (Modules is not null)
        {
            ReadOnlySpan<GameModule> modules = Modules.All;
            for (int i = _loadedModules - 1; i >= 0; i--)
            {
                try
                {
                    modules[i].Unload(this);
                }
                catch (Exception exception)
                {
                    // Told and gone past: the parts below still close, and the error a failed start threw stays the one that is seen.
                    Engine.Log.Category("Game").Write(LogLevel.Error, "Unloading a module failed: " + exception);
                }
            }
        }

        if (UI is not null)
        {
            UI.Dispose();
        }

        if (Input is not null)
        {
            Input.Dispose();
        }

        if (Direction is not null)
        {
            Direction.Dispose();
        }

        if (Audio is not null)
        {
            Audio.Dispose();
        }

        if (Solids is not null)
        {
            Solids.Dispose();
        }

        if (Graphics is not null)
        {
            Graphics.Dispose();
        }

        if (Animation is not null)
        {
            Animation.Dispose();
        }

        if (Physics is not null)
        {
            Physics.Dispose();
        }

        if (_savesFolder is not null)
        {
            _savesFolder.Dispose();
        }

        if (_ownsEngine)
        {
            Engine.Dispose();
        }
    }

    private static ulong ChooseSeed(ulong seed)
    {
        if (seed != 0)
        {
            return seed;
        }

        return (ulong)Stopwatch.GetTimestamp();
    }

    private static IFileSource ChooseSavesFolder(GameOptions options, out FolderSource? made)
    {
        made = null;
        if (options.Saves is not null)
        {
            return options.Saves;
        }

        if (options.SavesFolder is not null)
        {
            made = new FolderSource(options.SavesFolder);
            return made;
        }

        return new MemoryFileSource("saves");
    }
}
