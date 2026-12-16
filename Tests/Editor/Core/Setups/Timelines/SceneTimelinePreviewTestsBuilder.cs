using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Core.Tests.Scenes;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Editor.Core.Tests.Setups.Timelines;

/// <summary>
/// Builds the Timelines view's preview over a level of the test game: a Crate and a Bell, nothing animated, and a setup file holding
/// one Bow timeline whose Keeper is its player and whose Bell is named.
/// </summary>
internal sealed class SceneTimelinePreviewTestsBuilder : IDisposable
{
    public const string Setup = "Keeper.slanim";

    public const string Timeline = "Bow";

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();

    public EditorScene Open()
    {
        string entities = "{ \"id\": \"0000000000000001\", \"name\": \"Crate\", \"transform\": {} }, "
            + "{ \"id\": \"0000000000000002\", \"name\": \"Bell\", \"transform\": { \"position\": [2, 0, 0] } }";
        return _scene.Open("Scenes/Yard.slscene", entities);
    }

    public SceneTimelinePreview Build()
    {
        EditorScene scene = Open();
        return new SceneTimelinePreview(scene, ReadNothing);
    }

    public static PoseGraphFile MakeFile()
    {
        PoseGraphFile file = new PoseGraphFile();
        TimelineFile timeline = new TimelineFile();
        TimelineBinding player = new TimelineBinding();
        player.Name = "Keeper";
        player.Source = TimelineBindingSource.Player;
        timeline.Bindings.Add(player);
        TimelineBinding named = new TimelineBinding();
        named.Name = "Bell";
        named.Source = TimelineBindingSource.Named;
        named.Entity = "Bell";
        timeline.Bindings.Add(named);
        file.Timelines.Add(Timeline, timeline);
        return file;
    }

    public static TimelinePreviewRequest MakeRequest(string chosen)
    {
        Dictionary<string, TimelineChoice> entities = new Dictionary<string, TimelineChoice>();
        entities.Add("Keeper", TimelineChoice.Of(chosen));
        return new TimelinePreviewRequest(Setup, MakeFile(), 0, Timeline, entities, 0.5f, null, false);
    }

    public void Dispose()
    {
        _scene.Dispose();
    }

    private static byte[]? ReadNothing(string path)
    {
        return null;
    }
}
