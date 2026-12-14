using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>
/// Starts NoesisGUI once per process and sends its log to the engine's. Without a licence Noesis runs as an evaluation, which stops
/// drawing views ten minutes into a session; the licence's name and key come from the <c>NOESIS_LICENSE_NAME</c> and
/// <c>NOESIS_LICENSE_KEY</c> environment variables. The Inspector (Noesis's live view of the controls) listens only when asked for.
/// </summary>
public static class NoesisRuntime
{
    private static readonly Lock Gate = new();
    private static ILogger? _logger;
    private static bool _started;

    public static void Start(ILogger logger, bool inspector = false)
    {
        lock (Gate)
        {
            _logger = logger;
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

            if (!inspector)
            {
                Noesis.GUI.DisableInspector();
            }

            Noesis.GUI.Init();
            _started = true;
        }
    }

    private static void OnLog(Noesis.LogLevel level, string channel, string message)
    {
        ILogger? logger = _logger;
        if (logger is null)
        {
            return;
        }

        switch (level)
        {
            case Noesis.LogLevel.Error:
                logger.LogError("Noesis {Channel}: {Message}", channel, message);
                break;
            case Noesis.LogLevel.Warning:
                logger.LogWarning("Noesis {Channel}: {Message}", channel, message);
                break;
            default:
                logger.LogDebug("Noesis {Channel}: {Message}", channel, message);
                break;
        }
    }
}
