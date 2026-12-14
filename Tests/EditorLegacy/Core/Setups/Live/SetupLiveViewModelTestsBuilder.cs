using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EditorLegacy.Core.Setups.Live;
using FlickerVoid.EditorLegacy.Core.Tests.Setups;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Live;

/// <summary>
/// Builds the live view of the humanoid setup the states tests edit, over fake characters: the Protagonist and the Innkeeper play it,
/// the Protagonist standing in Idle playing Idle, at a speed of 0.
/// </summary>
internal sealed class SetupLiveViewModelTestsBuilder
{
    public const string Setup = "Characters/Humanoid.fvanim";

    private readonly SetupStatesViewModelTestsBuilder _setup = new();

    public SetupLiveViewModelTestsBuilder()
    {
        Characters.Characters.Add(new LiveCharacter("Protagonist", Entity.Null));
        Characters.Characters.Add(new LiveCharacter("Innkeeper", Entity.Null));
        Show("Protagonist", "Idle", "Idle", 0.5f, 0);
    }

    public FakeLiveCharacters Characters { get; } = new();

    public SetupStatesViewModel States { get; private set; } = null!;

    public SetupParametersViewModel Parameters { get; private set; } = null!;

    public List<string> Statuses { get; } = [];

    /// <summary>Sets what the character's FullBody machine does on the next read.</summary>
    public void Show(string character, string state, string playing, float time, float speed, bool blending = false, params string[] tags)
    {
        ShowAt(character, state, playing, time, 0, speed, blending, tags);
    }

    /// <summary>Sets what the character's FullBody machine does on the next read, at the share of its loop played.</summary>
    public void ShowAt(string character, string state, string playing, float time, float phase, float speed, bool blending = false, params string[] tags)
    {
        LiveMachine machine = new("FullBody", state, playing, time, blending) { Phase = phase };
        Dictionary<string, float> parameters = new() { ["Move.Speed"] = speed, ["Turn.Speed"] = 0 };
        Characters.Frames[character] = new LiveFrame(0, [machine], parameters, tags, null);
    }

    public SetupLiveViewModel Build()
    {
        States = _setup.Build();
        Parameters = new SetupParametersViewModel(_setup.Setup, static () => { });
        return new SetupLiveViewModel(Setup, States, Parameters, Characters, Statuses.Add);
    }
}
