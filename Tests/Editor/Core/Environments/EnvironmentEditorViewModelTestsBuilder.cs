using Straylight.Editor.Core.Environments;

namespace Straylight.Editor.Core.Tests.Environments;

/// <summary>
/// Builds the environment editor over an environment written as JSON, by default exposure rising in a straight line from
/// 0.2 at midnight to 1 at noon and a fog colour, counting the edits it reports; its curve view is 240 by 100 pixels.
/// </summary>
internal sealed class EnvironmentEditorViewModelTestsBuilder
{
    public const string Street = """
        {
          "values": {
            "exposure": { "keys": [ { "time": 0, "value": 0.2, "ease": "linear" }, { "time": 12, "value": 1, "ease": "linear" } ] },
            "fogColor": { "keys": [ { "time": 6, "value": [0.5, 0.6, 0.7] } ] }
          }
        }
        """;

    private string _json = Street;

    public EnvironmentCurves Environment { get; private set; } = new EnvironmentCurves();

    public int Edits { get; private set; }

    public EnvironmentEditorViewModelTestsBuilder WithEnvironment(string json)
    {
        _json = json;
        return this;
    }

    public EnvironmentEditorViewModel Build()
    {
        Environment = EnvironmentCurves.Read(_json);
        EnvironmentEditorViewModel editor = new EnvironmentEditorViewModel("Street", Environment, CountEdit);
        editor.Curves.Range.Resize(240, 100);
        return editor;
    }

    private void CountEdit()
    {
        Edits++;
    }
}
