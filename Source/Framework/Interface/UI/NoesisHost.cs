using System;
using System.Threading;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Services.Logging;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI;

/// <summary>
/// Starts NoesisGUI once a process, with its XAML, fonts and pictures read from the sources views come from, and sends its log, and
/// what the views' code throws, to the interface's; keeps the cursor its controls ask for, and hands them the clipboard. Without a licence Noesis runs as an evaluation, which stops drawing ten minutes into a session; the licence's name and
/// key come from the <c>NOESIS_LICENSE_NAME</c> and <c>NOESIS_LICENSE_KEY</c> environment variables. The Inspector stays off.
/// </summary>
internal static class NoesisHost
{
    private static readonly Lock Gate = new Lock();
    private static LogCategory? _log;
    private static int _errors;
    private static bool _started;
    private static string _copied = "";

    /// <summary>The window whose clipboard text is copied to; null keeps it in the program, as in tests.</summary>
    public static Window? Window;

    /// <summary>The look of the pointer the control under it asks for.</summary>
    public static CursorShape Cursor;

    /// <summary>Exceptions of the interface's own code told since the program started.</summary>
    public static int Errors
    {
        get
        {
            return _errors;
        }
    }

    /// <summary>Starts Noesis the first time; later calls send its log to the newest category.</summary>
    public static void Start(LogCategory log)
    {
        lock (Gate)
        {
            _log = log;
            if (_started)
            {
                return;
            }

            Noesis.Log.SetLogCallback(OnLog);
            Noesis.Error.SetUnhandledCallback(OnUnhandled);
            string? name = Environment.GetEnvironmentVariable("NOESIS_LICENSE_NAME");
            string? key = Environment.GetEnvironmentVariable("NOESIS_LICENSE_KEY");
            if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(key))
            {
                Noesis.GUI.SetLicense(name, key);
            }

            Noesis.GUI.DisableInspector();
            Noesis.GUI.Init();
            Noesis.GUI.SetCursorCallback(OnCursor);

            // Noesis uses the Windows clipboard itself and has none elsewhere.
            if (!OperatingSystem.IsWindows())
            {
                Noesis.GUI.SetClipboardCallbacks(GetClipboard, SetClipboard);
            }

            ViewSources.Install();
            _started = true;
        }
    }

    /// <summary>Tells an exception of the interface's own code, which the frame goes on after, with where it was thrown.</summary>
    public static void Report(string what, Exception exception)
    {
        _errors++;
        LogCategory? log = _log;
        if (log is not null)
        {
            log.Write(LogLevel.Error, what + ": " + exception);
        }
    }

    // Noesis catches what a command, a binding or a control's event throws and would say nothing of it.
    private static void OnUnhandled(Exception exception)
    {
        Report("A view's command, binding or event threw", exception);
    }

    private static void OnCursor(Noesis.View view, Noesis.Cursor? cursor)
    {
        Noesis.CursorType type = Noesis.CursorType.Arrow;
        if (cursor is not null)
        {
            type = cursor.Type;
        }

        Cursor = ToShape(type);
    }

    private static CursorShape ToShape(Noesis.CursorType type)
    {
        switch (type)
        {
            case Noesis.CursorType.None:
                return CursorShape.Hidden;
            case Noesis.CursorType.No:
                return CursorShape.No;
            case Noesis.CursorType.AppStarting:
                return CursorShape.WaitArrow;
            case Noesis.CursorType.Cross:
                return CursorShape.Cross;
            case Noesis.CursorType.IBeam:
                return CursorShape.Text;
            case Noesis.CursorType.SizeAll:
                return CursorShape.SizeAll;
            case Noesis.CursorType.SizeNESW:
                return CursorShape.SizeNesw;
            case Noesis.CursorType.SizeNS:
                return CursorShape.SizeNs;
            case Noesis.CursorType.SizeNWSE:
                return CursorShape.SizeNwse;
            case Noesis.CursorType.SizeWE:
                return CursorShape.SizeWe;
            case Noesis.CursorType.Wait:
                return CursorShape.Wait;
            case Noesis.CursorType.Hand:
                return CursorShape.Hand;
            default:
                return CursorShape.Arrow;
        }
    }

    private static string GetClipboard()
    {
        if (Window is null)
        {
            return _copied;
        }

        return Window.Clipboard;
    }

    private static void SetClipboard(string text)
    {
        _copied = text;
        if (Window is not null)
        {
            Window.Clipboard = text;
        }
    }

    private static void OnLog(Noesis.LogLevel level, string channel, string message)
    {
        LogCategory? log = _log;
        if (log is null)
        {
            return;
        }

        LogLevel written = LogLevel.Debug;
        if (level == Noesis.LogLevel.Error)
        {
            written = LogLevel.Error;
        }
        else if (level == Noesis.LogLevel.Warning)
        {
            written = LogLevel.Warning;
        }

        // The evaluation's notice, at every start without a licence, tells how it behaves; it is no fault of a view.
        if (message.StartsWith("[TRIAL]", StringComparison.Ordinal))
        {
            written = LogLevel.Information;
        }

        if (!log.IsOn(written))
        {
            return;
        }

        string text = "Noesis " + channel + ": " + message;
        if (channel.Length == 0)
        {
            text = "Noesis: " + message;
        }

        log.Write(written, text);
    }
}
