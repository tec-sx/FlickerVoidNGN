namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>Builds a layer check over the engine's six layers, the projects placed on them and the references between them.</summary>
internal sealed class LayerCheckTestsBuilder
{
    private readonly Dictionary<string, string[]> _layers = new()
    {
        ["foundation"] = ["foundation"],
        ["core"] = ["foundation", "core"],
        ["kit"] = ["foundation", "core", "kit"],
        ["tools"] = ["foundation", "core", "tools"],
        ["editor"] = ["foundation", "core", "tools", "editor"],
        ["program"] = ["foundation", "core", "kit", "tools"],
    };

    private readonly HashSet<string> _kitLayers = ["kit"];
    private readonly HashSet<string> _testUses = ["tools"];
    private readonly Dictionary<string, string[]> _kits = [];
    private readonly Dictionary<string, ProjectPlace> _places = [];
    private readonly List<KnownCrossing> _known = [];
    private readonly ProjectGraph _graph = new();

    public ProjectGraph Graph => _graph;

    public LayerCheckTestsBuilder WithKit(string name, params string[] dependencies)
    {
        _kits[name] = dependencies;
        return this;
    }

    /// <summary>Places a project on a layer and adds it to the solutions.</summary>
    public LayerCheckTestsBuilder WithProject(string path, string layer, string? kit = null)
    {
        _places[path] = new ProjectPlace(layer, kit);
        _graph.Add(path, []);
        return this;
    }

    /// <summary>Places a project on a layer without adding it to the solutions.</summary>
    public LayerCheckTestsBuilder WithPlaceOnly(string path, string layer)
    {
        _places[path] = new ProjectPlace(layer, null);
        return this;
    }

    /// <summary>Adds a project to the solutions without placing it.</summary>
    public LayerCheckTestsBuilder WithUnplaced(string path)
    {
        _graph.Add(path, []);
        return this;
    }

    public LayerCheckTestsBuilder WithReference(string from, string to)
    {
        _graph.AddReference(from, to);
        return this;
    }

    public LayerCheckTestsBuilder WithKnown(string from, string to)
    {
        _known.Add(new KnownCrossing(from, to, "Moves in a later step."));
        return this;
    }

    public LayerCheck Build()
    {
        Dictionary<string, LayerRule> layers = [];
        foreach (KeyValuePair<string, string[]> layer in _layers)
        {
            HashSet<string> uses = [.. layer.Value];
            bool holdsKits = _kitLayers.Contains(layer.Key);
            layers[layer.Key] = new LayerRule(uses, holdsKits);
        }

        Dictionary<string, IReadOnlySet<string>> kits = [];
        foreach (KeyValuePair<string, string[]> kit in _kits)
        {
            HashSet<string> needs = [.. kit.Value];
            kits[kit.Key] = needs;
        }

        LayerMap map = new(layers, kits, _testUses, _places, _known);
        return new LayerCheck(map);
    }

    /// <summary>The problems the check finds in the graph built so far.</summary>
    public IReadOnlyList<LayerProblem> Check()
    {
        LayerCheck check = Build();
        return check.Check(_graph);
    }
}
