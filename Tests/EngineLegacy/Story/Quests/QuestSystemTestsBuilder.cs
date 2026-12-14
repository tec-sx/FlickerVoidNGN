using FlickerVoid.EngineLegacy.Flow;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Entities;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Saves;
using FlickerVoid.EngineLegacy.Story.Quests;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Story.Tests.Quests;

/// <summary>Builds a running game with flow and story over quest and flow files in a temporary content folder.</summary>
internal sealed class QuestSystemTestsBuilder : IDisposable
{
    private readonly string _folder;
    private DataAssets? _data;

    public QuestSystemTestsBuilder()
    {
        string folderName = Guid.NewGuid().ToString("N");
        string tempPath = Path.GetTempPath();
        _folder = Path.Combine(tempPath, folderName);
        Directory.CreateDirectory(_folder);
    }

    public Game Game { get; } = new(NullLoggerFactory.Instance);

    public QuestSystem Quests { get; private set; } = null!;

    public SaveSystem Saves { get; private set; } = null!;

    public DataAssets Data => _data!;

    public QuestSystemTestsBuilder WithFile(string path, string json)
    {
        string fullPath = Path.Combine(_folder, path);
        string? folder = Path.GetDirectoryName(fullPath);
        Directory.CreateDirectory(folder!);
        File.WriteAllText(fullPath, json);
        return this;
    }

    /// <summary>A quest data asset whose id is <paramref name="id"/>, its other values given as JSON properties.</summary>
    public QuestSystemTestsBuilder WithQuest(string id, string properties = "")
    {
        string separator = properties.Length > 0 ? "," : "";
        return WithFile($"Quests/{id}.fvdata", $$"""{ "type": "quest", "id": "{{id}}"{{separator}} {{properties}} }""");
    }

    /// <summary>An entity whose <see cref="Mark"/> is <paramref name="value"/>, which the <c>mark</c> effect writes.</summary>
    public static IEntityView Marked(int value)
    {
        IEntityView view = Substitute.For<IEntityView>();
        view.TryGet(out Arg.Any<Mark>()).Returns(call =>
        {
            call[0] = new Mark(value);
            return true;
        });
        return view;
    }

    /// <summary>Adds flow, story, the <c>mark</c> effect and the content services, then runs the first step, which starts the quests.</summary>
    public QuestSystemTestsBuilder Build()
    {
        Game.Data.AddResolver(QuestSystemTestsJsonContext.Default);
        Game.Data.RegisterDerived<Effect, MarkEffect>("mark");
        ContentManager content = new(_folder);
        _data = new DataAssets(content, Game.Data);
        Game.Services.AddService(_data);
        Game.AddFlow();
        Game.Services.AddService(new FlowGraphs(content, Game.Data));
        SaveSettings saves = new() { Folder = Path.Combine(_folder, ".saves") };
        Saves = Game.AddSaves(saves);
        Game.AddStory();
        Quests = Game.Services.GetService<QuestSystem>()!;
        Game.Tick(TimeSpan.Zero);
        return this;
    }

    public List<T> Collect<T>()
        where T : struct
    {
        List<T> sent = [];
        Game.Events.Handle((in T value) => sent.Add(value));
        return sent;
    }

    public void Dispose()
    {
        Game.Dispose();
        _data?.Dispose();
        Directory.Delete(_folder, recursive: true);
    }
}
