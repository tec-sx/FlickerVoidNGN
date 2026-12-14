using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Logic;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups;

public sealed class SetupParametersViewModelTests
{
    private readonly PoseGraphFile _setup = new();
    private int _edits;

    public SetupParametersViewModelTests()
    {
        _setup.Parameters["Move.Speed"] = new SetupParameter { Binding = new ParameterBinding { From = "Mover.Speed" } };
        _setup.Parameters["Crowd.Energy"] = new SetupParameter { Default = 0.5f };
    }

    [Fact]
    public void ListsTheParametersWithWhatFillsThem()
    {
        SetupParametersViewModel parameters = Build();

        parameters.Rows.Select(static row => (row.Name, row.Source, row.Value)).Should().Equal(
            ("Move.Speed", "Mover.Speed", 0f), ("Crowd.Energy", "C#", 0.5f));
    }

    [Fact]
    public void AddsRenamesAndRemovesParameters()
    {
        SetupParametersViewModel parameters = Build();

        parameters.Add();
        parameters.Rows[^1].Name = "Look.Weight";
        parameters.Remove(parameters.Rows[0]);

        _setup.Parameters.Keys.Should().Equal("Crowd.Energy", "Look.Weight");
        _edits.Should().Be(3);
    }

    [Fact]
    public void SetsWhatFillsAParameterAndItsDefault()
    {
        SetupParametersViewModel parameters = Build();

        parameters.Rows[1].Source = "Ground.Slope";
        parameters.Rows[0].Source = "";
        parameters.Rows[1].Value = 1.5f;

        _setup.Parameters["Crowd.Energy"].Binding!.From.Should().Be("Ground.Slope");
        _setup.Parameters["Crowd.Energy"].Default.Should().Be(1.5f);
        _setup.Parameters["Move.Speed"].Binding.Should().BeNull();
        parameters.Rows[0].Source.Should().Be("C#");
    }

    [Fact]
    public void RefusesANameAnotherParameterHas()
    {
        SetupParametersViewModel parameters = Build();

        parameters.Rows[1].Name = "Move.Speed";

        _setup.Parameters.Keys.Should().Equal("Move.Speed", "Crowd.Energy");
        _edits.Should().Be(0);
    }

    private SetupParametersViewModel Build() => new(_setup, () => _edits++);
}
