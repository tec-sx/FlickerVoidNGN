using System;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Configuration;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Time;
using Straylight.Engine.Sound;
using Straylight.Engine.Threads;

namespace Straylight.Engine;

/// <summary>
/// The Engine layer as one object: it makes the services, then the managers, in a fixed order, owns them as fields, runs what
/// happens at the start and the end of every frame, and takes them down in reverse.
/// </summary>
public sealed class EngineCore : IDisposable
{
    public readonly Log Log;
    public readonly MemoryManager Memory;
    public readonly TimeManager Time;
    public readonly ConfigurationManager Configuration;
    public readonly ResourceManager Resources;
    public readonly ThreadManager Threads;

    /// <summary>Null when no input was asked for.</summary>
    public readonly InputManager? Input;

    /// <summary>Null when no graphics were asked for.</summary>
    public readonly GraphicsManager? Graphics;

    /// <summary>Null when no sound was asked for.</summary>
    public readonly SoundManager? Sound;

    private readonly LogCategory _log;
    private readonly Window? _window;
    private bool _exitRequested;
    private bool _disposed;

    private EngineCore(EngineOptions options)
    {
        Log = new Log(options.Log);
        _log = Log.Category("Engine");
        try
        {
            Memory = new MemoryManager(options.Memory, Log.Category("Memory"));
            Time = new TimeManager(options.ManualTime);
            Configuration = new ConfigurationManager(Log.Category("Configuration"));
            Resources = new ResourceManager(options.Resources, Log.Category("Resources"), Memory);
            ApplySettings(options);
            Threads = new ThreadManager(ChooseWorkers(options.Workers), Log.Category("Threads"));
            if (options.Input)
            {
                Input = new InputManager(Log.Category("Input"));
            }

            if (options.Graphics != null)
            {
                InputEvents? events = null;
                if (Input != null)
                {
                    events = Input.Events;
                }

                Graphics = new GraphicsManager(options.Graphics, Resources, Configuration, Memory, events, Log.Category("Graphics"));
                _window = Graphics.Window;
            }

            if (options.Sound != null)
            {
                Sound = new SoundManager(options.Sound, Resources, Configuration, Memory, Threads, Log.Category("Sound"));
            }
        }
        catch (Exception exception)
        {
            if (_log.IsOn(LogLevel.Critical))
            {
                _log.Write(LogLevel.Critical, "The engine could not start.", exception);
            }

            // What failed while starting is the exception the caller gets; a failure while taking down is logged, never thrown over it.
            try
            {
                DisposeParts();
            }
            catch (Exception second)
            {
                _log.Write(LogLevel.Error, "Taking down the parts made before that failed as well.", second);
                Log.Dispose();
            }

            throw;
        }
    }

    /// <summary>Makes every part the options ask for, in the order Log, Memory, Time, Configuration, Resources, Threads, Input, Graphics, Sound.</summary>
    public static EngineCore Create(EngineOptions options)
    {
        return new EngineCore(options);
    }

    /// <summary>
    /// Starts a frame: the clock, which waits where frames are limited, the window's events, input, and the files that changed. Returns false, with no frame to run, once
    /// exit was asked, the window is closing or the graphics device is lost.
    /// </summary>
    public bool BeginFrame()
    {
        if (_exitRequested)
        {
            return false;
        }

        if (Graphics != null && Graphics.IsDeviceLost)
        {
            // The device logged what it lost and why; this line says what the engine does about it.
            _log.Write(LogLevel.Critical, "The graphics device is lost, so the engine begins no more frames.");
            _exitRequested = true;
            return false;
        }

        if (Graphics != null)
        {
            Time.MaxFrameRate = Graphics.MaxFrameRate;
        }

        Time.BeginFrame();
        if (_window != null)
        {
            _window.PumpEvents();
        }

        if (Input != null)
        {
            Input.BeginFrame();
        }

        Resources.DeliverChanges();
        if (_window != null && _window.IsClosing)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Ends a frame: sound takes the voices that ended, input forgets the frame's presses, the clock
    /// closes the frame's timings, and the log's outputs are flushed when the frame wrote a line.
    /// </summary>
    public void EndFrame()
    {
        if (Sound != null)
        {
            Sound.Update();
        }

        if (Input != null)
        {
            Input.EndFrame();
        }

        Memory.EndFrame();
        Time.EndFrame();
        Log.EndFrame();
    }

    /// <summary>The next <see cref="BeginFrame"/> returns false.</summary>
    public void RequestExit()
    {
        _exitRequested = true;
    }

    /// <summary>Takes the parts down in the reverse of the order they were made.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisposeParts();
    }

    private static int ChooseWorkers(int workers)
    {
        if (workers < 0)
        {
            return ThreadManager.DefaultWorkerCount(Environment.ProcessorCount);
        }

        return workers;
    }

    private void ApplySettings(EngineOptions options)
    {
        if (options.SettingsFile != null)
        {
            if (Resources.Exists(options.SettingsFile))
            {
                string json = Resources.ReadText(options.SettingsFile);
                Configuration.Apply(json);
            }
            else if (_log.IsOn(LogLevel.Warning))
            {
                LogMissing(options.SettingsFile);
            }
        }

        if (options.UserSettingsFile != null && Resources.Exists(options.UserSettingsFile))
        {
            string json = Resources.ReadText(options.UserSettingsFile);
            Configuration.ApplyPlayer(json);
        }

        for (int i = 0; i < options.RunSettings.Length; i++)
        {
            string setting = options.RunSettings[i];
            int equals = setting.IndexOf('=');
            if (equals <= 0)
            {
                throw new FormatException("'" + setting + "' is no setting: give a variable's name and its value, as in r.VSync=true.");
            }

            string name = setting.Substring(0, equals);
            string text = setting.Substring(equals + 1);
            Configuration.SetForRun(name, text);
        }
    }

    private void LogMissing(string path)
    {
        Span<char> buffer = stackalloc char[256];
        LogText text = new LogText(buffer);
        text.Append("The game's settings file ");
        text.Append(path);
        text.Append(" is missing; the defaults stand.");
        _log.Write(LogLevel.Warning, text.AsSpan());
    }

    // Parts the constructor did not reach are null, so a failed start takes down only what it made.
    private void DisposeParts()
    {
        if (Sound != null)
        {
            Sound.Dispose();
        }

        if (Graphics != null)
        {
            Graphics.Dispose();
        }

        if (Threads != null)
        {
            Threads.Dispose();
        }

        if (Resources != null)
        {
            Resources.Dispose();
        }

        if (Memory != null)
        {
            Memory.Dispose();
        }

        Log.Dispose();
    }
}
