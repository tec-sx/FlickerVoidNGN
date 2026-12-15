using System;
using System.Threading;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI;

/// <summary>
/// Starts NoesisGUI once a process, with its XAML, fonts and pictures read from the sources views come from, and sends its log to the
/// interface's. Without a licence Noesis runs as an evaluation, which stops drawing ten minutes into a session; the licence's name and
/// key come from the <c>NOESIS_LICENSE_NAME</c> and <c>NOESIS_LICENSE_KEY</c> environment variables. The Inspector stays off.
/// </summary>
internal static class NoesisHost
{
    private static readonly Lock Gate = new Lock();
    private static LogCategory? _log;
    private static bool _started;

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
            string? name = Environment.GetEnvironmentVariable("NOESIS_LICENSE_NAME");
            string? key = Environment.GetEnvironmentVariable("NOESIS_LICENSE_KEY");
            if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(key))
            {
                Noesis.GUI.SetLicense(name, key);
            }

            Noesis.GUI.DisableInspector();
            Noesis.GUI.Init();
            ViewSources.Install();
            _started = true;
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
