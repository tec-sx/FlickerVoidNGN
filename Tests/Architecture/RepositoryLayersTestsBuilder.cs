using FlickerVoid.Architecture.Tests.Layers;

namespace FlickerVoid.Architecture.Tests;

/// <summary>Reads the engine repository's layer map and solutions, found by walking up from the test's output folder.</summary>
internal sealed class RepositoryLayersTestsBuilder
{
    private const string MapFile = "Layers.json";
    private const string MainSolution = "FlickerVoidNGN.slnx";

    private static readonly string[] Solutions = [MainSolution, "Samples/FlickerVoid.Samples.slnx"];

    public IReadOnlyList<LayerProblem> Check()
    {
        string root = FindRoot();
        string mapPath = Path.Combine(root, MapFile);
        LayerMap map = LayerMap.Read(mapPath);
        ProjectGraph graph = ProjectGraph.Read(root, Solutions);
        LayerCheck check = new(map);
        return check.Check(graph);
    }

    private static string FindRoot()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder != null)
        {
            string solution = Path.Combine(folder.FullName, MainSolution);
            if (File.Exists(solution))
            {
                return folder.FullName;
            }

            folder = folder.Parent;
        }

        throw new DirectoryNotFoundException($"No folder above {AppContext.BaseDirectory} holds {MainSolution}.");
    }
}
