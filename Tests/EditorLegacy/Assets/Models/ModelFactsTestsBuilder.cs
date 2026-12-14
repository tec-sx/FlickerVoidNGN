using FlickerVoid.EditorLegacy.Assets.Models;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Models;

/// <summary>Writes a test model into a temporary folder and reads its facts.</summary>
internal sealed class ModelFactsTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public ModelFactsTestsBuilder()
    {
        Directory.CreateDirectory(_folder);
    }

    public TestModel Model { get; } = new();

    public ModelFacts Build()
    {
        string fullPath = Path.Combine(_folder, "Model.glb");
        Model.Write(fullPath);
        return ModelFacts.Read(fullPath);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }
}
