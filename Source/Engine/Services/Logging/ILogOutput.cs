namespace Straylight.Engine.Services.Logging;

/// <summary>Somewhere written messages go, such as a terminal or a file; called once for each message, under the log's lock.</summary>
public interface ILogOutput
{
    void Write(in LogEntry entry);

    void Flush();
}
