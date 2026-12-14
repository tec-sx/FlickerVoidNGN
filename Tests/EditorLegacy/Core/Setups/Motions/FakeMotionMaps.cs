using FlickerVoid.EditorLegacy.Core.Setups.Motions;
using FlickerVoid.EngineLegacy.Animation.Logic;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Motions;

/// <summary>Motion maps held in memory, recording which were edited.</summary>
internal sealed class FakeMotionMaps : ISetupMotionMaps
{
    public Dictionary<string, MotionMapFile> Files { get; } = [];

    public List<string> Edits { get; } = [];

    public MotionMapFile? Open(string path) => Files.GetValueOrDefault(path);

    public void Edited(string path) => Edits.Add(path);
}
