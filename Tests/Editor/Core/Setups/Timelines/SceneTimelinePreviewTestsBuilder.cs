using System.Text.Json;

using FlickerVoid.Editor.Core.Setups.Timelines;
using FlickerVoid.Editor.Core.Tests.Scenes;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Graphs.Nodes;
using FlickerVoid.Engine.Animation.Serialization;
using FlickerVoid.Engine.Animation.Timelines;

namespace FlickerVoid.Editor.Core.Tests.Setups.Timelines;

/// <summary>
/// Builds the Timelines view's preview over a level holding a Slider (<see cref="EditorSceneTestsBuilder.Slider"/>) whose animator
/// plays the Slider setup: one Body scope, and a Slide timeline whose Actor (its player) plays the model's Slide take into it for a
/// second.
/// </summary>
internal sealed class SceneTimelinePreviewTestsBuilder : IDisposable
{
    public const string Setup = "Slider.fvanim";

    public const string Timeline = "Slide";

    private const string Level = """{ "entities": [ { "name": "Slider", "components": { "transform": {}, "meshRenderer": { "mesh": "Slider.glb" }, "animator": { "setup": "Slider.fvanim" } } } ] }""";

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder().WithSlider();

    public SceneTimelinePreviewTestsBuilder()
    {
        File = CreateSetup();
        string json = JsonSerializer.Serialize(File, AnimationJsonContext.Default.PoseGraphFile);
        _scene.WithFile(Setup, json).WithScene("Level.fvscene", Level).Open("Level.fvscene");
        Preview = new SceneTimelinePreview(_scene.Scene);
    }

    public PoseGraphFile File { get; }

    public SceneTimelinePreview Preview { get; }

    /// <summary>The preview's shot of the timeline at the time, the Slider bound as its Actor.</summary>
    public TimelineShot? Show(float time)
    {
        Dictionary<string, string> entities = new(StringComparer.Ordinal) { ["Actor"] = "Slider" };
        TimelinePreviewRequest request = new(Setup, File, 0, Timeline, entities, time, null, false);
        return Preview.Show(request);
    }

    public void Dispose()
    {
        Preview.Dispose();
        _scene.Dispose();
    }

    private static PoseGraphFile CreateSetup()
    {
        PoseGraphFile file = new() { Scopes = ["Body"] };
        file.Nodes.Add(new ScopeNode { Id = "body", Scope = "Body" });
        file.Nodes.Add(new OutputNode { Id = "output" });
        file.Links.Add(new GraphLink { From = "body", To = "output", Input = "Pose" });
        TimelineFile timeline = new();
        timeline.Bindings.Add(new TimelineBinding { Name = "Actor", Source = TimelineBindingSource.Player });
        TimelineLane lane = new() { Binding = "Actor", Kind = TimelineLaneKind.Play, Scope = "Body" };
        lane.Clips.Add(new PlayClip { Plays = "Slider.glb#Slide", Start = 0, Length = 1 });
        timeline.Lanes.Add(lane);
        file.Timelines[Timeline] = timeline;
        return file;
    }
}
