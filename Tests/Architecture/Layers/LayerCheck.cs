namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>
/// Checks a project graph against the layer map: kit needs one way and defined, every project placed, every place in a
/// solution, no reference to a layer its project's layer may not use, no kit using a kit it does not need, and every known
/// crossing still crossing.
/// </summary>
public sealed class LayerCheck(LayerMap map)
{
    private const string TestsFolder = "Tests/";
    private const string SourceFolder = "Source/";
    private const string TestsSuffix = ".Tests.csproj";
    private const string ProjectSuffix = ".csproj";

    public IReadOnlyList<LayerProblem> Check(ProjectGraph graph)
    {
        List<LayerProblem> problems = [];
        HashSet<string> reported = [];
        HashSet<(string From, string To)> crossings = [];
        CheckKits(problems);

        foreach (string place in map.Places.Keys)
        {
            if (!graph.Projects.Contains(place))
            {
                problems.Add(new LayerProblem(LayerProblemKind.Missing, place, null,
                    $"Layers.json places {place}, which no solution lists: take it out or correct its path."));
            }
        }

        foreach (string project in graph.Projects)
        {
            Placement? from = Place(project, problems, reported);
            if (from == null)
            {
                continue;
            }

            foreach (string reference in graph.GetReferences(project))
            {
                Placement? to = Place(reference, problems, reported);
                if (to == null)
                {
                    continue;
                }

                LayerProblem? crossing = Cross(project, from, reference, to);
                if (crossing == null)
                {
                    continue;
                }

                crossings.Add((project, reference));
                if (!IsKnown(project, reference))
                {
                    problems.Add(crossing);
                }
            }
        }

        foreach (KnownCrossing known in map.Known)
        {
            if (!crossings.Contains((known.From, known.To)))
            {
                problems.Add(new LayerProblem(LayerProblemKind.StaleKnown, known.From, known.To,
                    $"Layers.json lists {known.From} using {known.To} as a known crossing, but it no longer crosses: take it out."));
            }
        }

        return problems;
    }

    private void CheckKits(List<LayerProblem> problems)
    {
        List<string> kits = [.. map.Kits.Keys];
        kits.Sort(StringComparer.Ordinal);
        foreach (string kit in kits)
        {
            foreach (string need in GetNeeds(kit))
            {
                if (!map.Kits.ContainsKey(need))
                {
                    problems.Add(new LayerProblem(LayerProblemKind.KitNeeds, kit, need,
                        $"The kit {kit} needs {need}, which Layers.json does not define."));
                }
            }
        }

        Dictionary<string, bool> visited = [];
        List<string> path = [];
        foreach (string kit in kits)
        {
            VisitKit(kit, visited, path, problems);
        }
    }

    /// <summary>Walks a kit's needs depth first; <paramref name="visited"/> holds false while a kit is on the path.</summary>
    private void VisitKit(string kit, Dictionary<string, bool> visited, List<string> path, List<LayerProblem> problems)
    {
        if (visited.TryGetValue(kit, out bool done))
        {
            if (!done)
            {
                int start = path.IndexOf(kit);
                IEnumerable<string> members = path.Skip(start);
                string circle = string.Join(", ", members);
                problems.Add(new LayerProblem(LayerProblemKind.KitNeeds, path[^1], kit,
                    $"The kits {circle} need each other in a circle. Needs go one way: take one of them out in Layers.json."));
            }

            return;
        }

        if (!map.Kits.ContainsKey(kit))
        {
            return;
        }

        visited[kit] = false;
        path.Add(kit);
        foreach (string need in GetNeeds(kit))
        {
            VisitKit(need, visited, path, problems);
        }

        path.RemoveAt(path.Count - 1);
        visited[kit] = true;
    }

    private List<string> GetNeeds(string kit)
    {
        List<string> needs = [.. map.Kits[kit]];
        needs.Sort(StringComparer.Ordinal);
        return needs;
    }

    private Placement? Place(string project, List<LayerProblem> problems, HashSet<string> reported)
    {
        if (map.Places.TryGetValue(project, out ProjectPlace? place))
        {
            return Validate(project, place, null, problems, reported);
        }

        string? subject = GetSubject(project);
        if (subject != null && map.Places.TryGetValue(subject, out ProjectPlace? subjectPlace))
        {
            return Validate(project, subjectPlace, subject, problems, reported);
        }

        if (reported.Add(project))
        {
            problems.Add(new LayerProblem(LayerProblemKind.Unplaced, project, null,
                $"{project} has no place in Layers.json: add it under projects with its layer, and its kit if it is kit material."));
        }

        return null;
    }

    private Placement? Validate(string project, ProjectPlace place, string? subject, List<LayerProblem> problems, HashSet<string> reported)
    {
        string? problem = null;
        if (!map.Layers.TryGetValue(place.Layer, out LayerRule? rule))
        {
            problem = $"{project} is placed on the layer {place.Layer}, which Layers.json does not define.";
        }
        else if (rule.HoldsKits && place.Kit == null)
        {
            problem = $"{project} is placed on the layer {place.Layer} without the kit it belongs to.";
        }
        else if (place.Kit != null && !map.Kits.ContainsKey(place.Kit))
        {
            problem = $"{project} is placed in the kit {place.Kit}, which Layers.json does not define.";
        }

        if (problem == null)
        {
            return new Placement(place, rule!, subject);
        }

        if (reported.Add(project))
        {
            problems.Add(new LayerProblem(LayerProblemKind.BadPlace, project, null, problem));
        }

        return null;
    }

    private LayerProblem? Cross(string project, Placement from, string reference, Placement to)
    {
        if (from.Subject == reference)
        {
            return null;
        }

        bool layerAllowed = from.Rule.Uses.Contains(to.Place.Layer);
        if (from.Subject != null && map.TestUses.Contains(to.Place.Layer))
        {
            layerAllowed = true;
        }

        if (!layerAllowed)
        {
            return new LayerProblem(LayerProblemKind.Upward, project, reference,
                $"{project} ({from.Describe()}) uses {reference} ({to.Describe()}), which its layer may not use. "
                + "Move the code down, let the two talk through an event, or list the crossing under known in Layers.json with its reason.");
        }

        string? fromKit = from.Place.Kit;
        string? toKit = to.Place.Kit;
        if (fromKit == null || toKit == null || fromKit == toKit || map.Kits[fromKit].Contains(toKit))
        {
            return null;
        }

        return new LayerProblem(LayerProblemKind.UndeclaredKit, project, reference,
            $"{project} (kit {fromKit}) uses {reference} (kit {toKit}), which the kit {fromKit} does not list under needs in Layers.json.");
    }

    private bool IsKnown(string project, string reference)
    {
        foreach (KnownCrossing known in map.Known)
        {
            if (known.From == project && known.To == reference)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The project a test project tests: <c>Tests/X/Name.Tests.csproj</c> tests <c>Source/X/Name.csproj</c>.</summary>
    private static string? GetSubject(string project)
    {
        if (!project.StartsWith(TestsFolder, StringComparison.Ordinal) || !project.EndsWith(TestsSuffix, StringComparison.Ordinal))
        {
            return null;
        }

        string middle = project[TestsFolder.Length..^TestsSuffix.Length];
        return SourceFolder + middle + ProjectSuffix;
    }

    private sealed record Placement(ProjectPlace Place, LayerRule Rule, string? Subject)
    {
        public string Describe()
        {
            string layer = Place.Layer;
            if (Place.Kit != null)
            {
                layer = $"{layer}, {Place.Kit}";
            }

            if (Subject != null)
            {
                layer = $"{layer}, test";
            }

            return layer;
        }
    }
}
