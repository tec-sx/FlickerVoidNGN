using System;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Data;
using Straylight.Editor.Core.Data;
using Straylight.Editor.Core.Flows;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Music.Files;

namespace Straylight.Editor.Tests;

[Collection(GameCollection.Name)]
public sealed class MainWindowViewModelDataTests : IDisposable
{
    private const string Bell = "Audio/Bell.slsound";
    private const string Perk = "Data/SilverTongue.sldata";
    private const string Mix = "Audio/Mix.slmix";

    private readonly MainWindowViewModelTestsBuilder _builder = new MainWindowViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void OpensASoundInTheDataTabAsTheOldEditorDid()
    {
        MainWindowViewModel main = _builder.WithFile(Bell, "{ \"clips\": [ \"Audio/Bell.ogg\" ], \"volume\": 0.8 }").ViewModel;

        _builder.OpenInBrowser(Bell, AssetTypes.Sound);

        main.SideTab.Should().Be(MainWindowViewModel.DataTab);
        DataObjectViewModel form = (DataObjectViewModel)main.DataContent!;
        form.Title.Should().Be("Bell");
        ((SoundFile)form.Target).Volume.Should().Be(0.8f);
        main.DataHeading.Should().Be(Bell);
    }

    [Fact]
    public void AnEditedModifierShowsAtOnceWhatItDoesToThePersonItIsTriedOn()
    {
        MainWindowViewModel main = _builder.WithFile(Perk, "{ \"type\": \"modifier\", \"id\": \"Perk.SilverTongue\", \"name\": { \"key\": \"Perk.SilverTongue.Name\", \"text\": \"Silver tongue\" }, \"lines\": [ { \"attribute\": \"Skill.Persuasion\", \"value\": 2 } ] }").ViewModel;
        _builder.OpenInBrowser(Perk, AssetTypes.Data);
        DataObjectViewModel form = (DataObjectViewModel)main.DataContent!;
        DefinitionPreviewViewModel preview = form.Preview!;
        string first = preview.Rows[0].After;
        DataObjectViewModel line = form.Lists[0].Items[0].Form;

        NumberField(line, "Value").Value = 4;

        form.Fields[0].Label.Should().Be("Name", "what every definition has comes first");
        preview.StandIn.Should().Be("Ada");
        preview.Name.Should().Be("Silver tongue");
        first.Should().Be("5");
        preview.Rows.Should().ContainSingle();
        preview.Rows[0].Name.Should().Be("Persuasion");
        preview.Rows[0].Before.Should().Be("3");
        preview.Rows[0].After.Should().Be("7");
        preview.Rows[0].IsBetter.Should().BeTrue();
    }

    [Fact]
    public void TheTableOfAKindSortsByAColumnAndMakesAnEditInEveryChosenRow()
    {
        MainWindowViewModel main = _builder.WithFile("Data/Persuasion.sldata", Skill("Skill.Persuasion", "Persuasion", 10))
            .WithFile("Data/Perception.sldata", Skill("Skill.Perception", "Perception", 5)).ViewModel;
        DefinitionTableViewModel table = main.CreateTable("attribute");
        DefinitionColumn most = table.Columns.Single(column => column.Label == "Most");
        string[] byName = table.Rows.Select(row => row.Name).ToArray();
        table.SortCommand.Execute(most);
        table.SortCommand.Execute(most);
        string[] byMost = table.Rows.Select(row => row.Name).ToArray();

        table.ChoosesAll = true;
        NumberFieldViewModel edited = (NumberFieldViewModel)table.Rows[0].Cells[most.Index].Field;
        edited.Value = 20;
        main.SaveAssets();

        byName.Should().Equal("Perception", "Persuasion");
        byMost.Should().Equal("Persuasion", "Perception");
        ((NumberFieldViewModel)table.Rows[1].Cells[most.Index].Field).Value.Should().Be(20);
        ReadText("Data/Perception.sldata").Should().Contain("\"most\": 20");
        ReadText("Data/Persuasion.sldata").Should().Contain("\"most\": 20").And.NotContain("isDerived", "it is worked out, not written");
    }

    [Fact]
    public void TheTableOfModifiersHasAColumnForEachNumberTheyChangeAndWritesALineWhereThereWasNone()
    {
        MainWindowViewModel main = _builder.WithFile(Perk, Modifier("Perk.SilverTongue", "Silver tongue", "{ \"attribute\": \"Skill.Persuasion\", \"value\": 2 }"))
            .WithFile("Data/Manners.sldata", Modifier("Perk.Manners", "Manners", "")).ViewModel;
        DefinitionTableViewModel table = main.CreateTable("modifier");
        DefinitionColumn persuasion = table.Columns[1];
        DefinitionCell manners = table.Rows[0].Cells[persuasion.Index];
        bool unsaid = manners.IsUnsaid;

        ((NumberFieldViewModel)manners.Field).Value = 3;
        main.SaveAssets();

        persuasion.Label.Should().Be("Persuasion");
        ((NumberFieldViewModel)table.Rows[1].Cells[persuasion.Index].Field).Value.Should().Be(2);
        unsaid.Should().BeTrue();
        manners.IsUnsaid.Should().BeFalse();
        string written = ReadText("Data/Manners.sldata");
        written.Should().Contain("\"attribute\": \"Skill.Persuasion\"").And.Contain("\"value\": 3");
    }

    [Fact]
    public void AColumnIsAddedForANumberNoLineChangesYet()
    {
        MainWindowViewModel main = _builder.WithFile("Data/Manners.sldata", Modifier("Perk.Manners", "Manners", "")).ViewModel;
        DefinitionTableViewModel table = main.CreateTable("modifier");
        int before = table.Columns.Count;
        DefinitionColumn levels = table.Columns.Single(column => column.Label == "Levels");
        DefinitionCell known = table.Rows[0].Cells[levels.Index];

        table.Others.Select(other => other.Name).Should().Equal("Persuasion");
        table.Others[0].Command.Execute(null);
        ((NumberFieldViewModel)table.Rows[0].Cells[0].Field).Value = 3;
        main.SaveAssets();

        table.Columns.Should().HaveCount(before + 1);
        table.Columns[1].Label.Should().Be("Persuasion");
        table.Others.Should().BeEmpty();
        table.Rows[0].Cells[levels.Index].Should().BeSameAs(known, "a column keeps its cells");
        ReadText("Data/Manners.sldata").Should().Contain("\"attribute\": \"Skill.Persuasion\"").And.Contain("\"value\": 3");
    }

    [Fact]
    public void ACellTellsWhetherItsLineAddsMultipliesOrSets()
    {
        MainWindowViewModel main = _builder.WithFile(Perk, Modifier("Perk.SilverTongue", "Silver tongue", "{ \"attribute\": \"Skill.Persuasion\", \"op\": \"set\", \"value\": 9 }, { \"attribute\": \"Skill.Persuasion\", \"op\": \"times\", \"value\": 1.5 }"))
            .WithFile("Data/Manners.sldata", Modifier("Perk.Manners", "Manners", "")).ViewModel;
        DefinitionTableViewModel table = main.CreateTable("modifier");
        DefinitionCell manners = table.Rows[0].Cells[0];
        DefinitionCell tongue = table.Rows[1].Cells[0];
        string? nothing = manners.Words;

        ((NumberFieldViewModel)manners.Field).Value = -3;

        tongue.Signs.Should().Be("=×");
        tongue.Words.Should().Be("Persuasion = 9\nPersuasion ×1.5");
        nothing.Should().BeNull();
        manners.Signs.Should().Be("+");
        manners.Words.Should().Be("Persuasion -3");
    }

    [Fact]
    public void ALineIsCalledByWhatItDoes()
    {
        MainWindowViewModel main = _builder.WithFile(Perk, Modifier("Perk.SilverTongue", "Silver tongue", "{ \"attribute\": \"Skill.Persuasion\", \"value\": 2 }")).ViewModel;
        _builder.OpenInBrowser(Perk, AssetTypes.Data);
        DataListViewModel lines = ((DataObjectViewModel)main.DataContent!).Lists[0];
        DataListItemViewModel line = lines.Items[0];
        string first = line.Title;
        List<string?> told = new List<string?>();
        line.PropertyChanged += (sender, change) => told.Add(change.PropertyName);

        NumberField(line.Form, "Value").Value = 1.5;
        EnumFieldViewModel op = (EnumFieldViewModel)line.Form.Fields.Single(field => field.Label == "Op");
        op.Value = op.Options[1];
        lines.Add(lines.Choices[0]);

        first.Should().Be("Persuasion +2");
        line.Title.Should().Be("Persuasion ×1.5");
        told.Should().Contain(nameof(DataListItemViewModel.Title));
        lines.Items[1].Title.Should().Be("Modifier Line", "it names nothing yet");
    }

    [Fact]
    public void AValueIsCopiedFromTheFirstChosenRowDownToTheOthers()
    {
        MainWindowViewModel main = _builder.WithFile("Data/Persuasion.sldata", Skill("Skill.Persuasion", "Persuasion", 10))
            .WithFile("Data/Perception.sldata", Skill("Skill.Perception", "Perception", 5)).ViewModel;
        DefinitionTableViewModel table = main.CreateTable("attribute");
        DefinitionColumn most = table.Columns.Single(column => column.Label == "Most");
        table.Rows[0].IsChosen = true;
        bool alone = table.HasSeveralChosen;
        table.Rows[1].IsChosen = true;

        table.CopyDownCommand.Execute(most);
        main.SaveAssets();

        alone.Should().BeFalse();
        table.HasSeveralChosen.Should().BeTrue();
        ReadText("Data/Persuasion.sldata").Should().Contain("\"most\": 5");
    }

    [Fact]
    public void ALineIsAddedToAModifierAndTakenAwayAgain()
    {
        MainWindowViewModel main = _builder.WithFile(Perk, Modifier("Perk.SilverTongue", "Silver tongue", "{ \"attribute\": \"Skill.Persuasion\", \"value\": 2 }")).ViewModel;
        _builder.OpenInBrowser(Perk, AssetTypes.Data);
        DataListViewModel lines = ((DataObjectViewModel)main.DataContent!).Lists[0];

        lines.Add(lines.Choices[0]);
        NumberField(lines.Items[1].Form, "Value").Value = 7;
        main.SaveAssets();
        string two = ReadText(Perk);
        lines.Remove(lines.Items[0]);
        main.SaveAssets();

        two.Should().Contain("\"value\": 2").And.Contain("\"value\": 7");
        ReadText(Perk).Should().NotContain("\"value\": 2").And.Contain("\"value\": 7");
    }

    [Fact]
    public void AFileWithATagNobodyDeclaredIsToldOfAndNotOpened()
    {
        MainWindowViewModel main = _builder.WithFile(Perk, Modifier("Perk.Unheard", "Unheard", "")).ViewModel;

        _builder.OpenInBrowser(Perk, AssetTypes.Data);

        main.DataContent.Should().BeNull();
        main.Viewport.Status.Should().Contain("Perk.Unheard");
        main.CreateTable("modifier").Problem.Should().Contain("Perk.Unheard");
    }

    [Fact]
    public void OpensAMixInTheDataTab()
    {
        MainWindowViewModel main = _builder.WithFile(Mix, "{ \"states\": [ { \"name\": \"Mix.Talking\" } ] }").ViewModel;

        _builder.OpenInBrowser(Mix, AssetTypes.Mix);

        DataObjectViewModel form = (DataObjectViewModel)main.DataContent!;
        ((MixSet)form.Target).States.Should().ContainSingle();
    }

    [Fact]
    public void UndoInTheDataTabShowsTheFileAsItWas()
    {
        MainWindowViewModel main = _builder.WithFile(Bell, "{ \"clips\": [ \"Audio/Bell.ogg\" ], \"volume\": 0.8 }").ViewModel;
        _builder.OpenInBrowser(Bell, AssetTypes.Sound);
        DataObjectViewModel form = (DataObjectViewModel)main.DataContent!;
        NumberFieldViewModel volume = Volume(form);

        volume.Value = 0.3;
        main.SidePanelFocused = true;
        main.UndoCommand.Execute(null);

        DataObjectViewModel shown = (DataObjectViewModel)main.DataContent!;
        ((SoundFile)shown.Target).Volume.Should().Be(0.8f);
        main.DataHeading.Should().Be(Bell);
    }

    [Fact]
    public void EditingAnotherFieldAfterDiscardDoesNotWriteBackTheDiscardedVolume()
    {
        MainWindowViewModel main = _builder.WithFile(Bell, "{ \"volume\": 0.8 }").ViewModel;
        _builder.OpenInBrowser(Bell, AssetTypes.Sound);
        DataObjectViewModel form = (DataObjectViewModel)main.DataContent!;
        Volume(form).Value = 0.3;
        main.SideTab = MainWindowViewModel.InspectorTab;

        main.DiscardAssets();
        main.SideTab.Should().Be(MainWindowViewModel.InspectorTab);
        DataObjectViewModel restored = (DataObjectViewModel)main.DataContent!;
        NumberField(restored, "Pitch").Value = 2;
        main.SaveAssets();
        _builder.OpenInBrowser(Bell, AssetTypes.Sound);
        DataObjectViewModel saved = (DataObjectViewModel)main.DataContent!;
        SoundFile sound = (SoundFile)saved.Target;
        sound.Volume.Should().Be(0.8f);
        sound.Pitch.Should().Be(2);
    }

    [Fact]
    public void DiscardRestoresOnlyTheEditedGraphAndKeepsItsCameraAndBoundHistory()
    {
        const string flow = "Bell.slflow";
        MainWindowViewModel main = _builder.WithFile(flow, "{}").WithFile("Other.slflow", "{}").ViewModel;
        List<FlowGraphViewModel> shown = new List<FlowGraphViewModel>();
        main.FlowRequested += Show;
        _builder.OpenInBrowser(flow, AssetTypes.Flow);
        UndoHistory history = main.GetFlowHistory(flow);
        shown[0].View.Pan(125, 32);
        shown[0].AddNode("start", 12, 15);
        _builder.OpenInBrowser("Other.slflow", AssetTypes.Flow);

        main.DiscardAssets();

        shown.Should().HaveCount(3);
        shown[2].Title.Should().Be("Bell");
        shown[2].Nodes.Should().BeEmpty();
        shown[2].View.OffsetX.Should().Be(125);
        history.CanUndo.Should().BeFalse();
        shown[2].AddNode("end", 15, 20);
        history.Undo().Should().BeTrue();
        shown[3].Nodes.Should().BeEmpty();
        main.HasUnsaved.Should().BeFalse();

        void Show(string path, FlowGraphViewModel graph)
        {
            shown.Add(graph);
        }
    }

    private static NumberFieldViewModel Volume(DataObjectViewModel form)
    {
        return NumberField(form, "Volume");
    }

    private static NumberFieldViewModel NumberField(DataObjectViewModel form, string label)
    {
        foreach (FieldViewModel field in form.Fields)
        {
            if (field.Label == label)
            {
                return (NumberFieldViewModel)field;
            }
        }

        throw new InvalidOperationException("The form has no " + label + ".");
    }

    private static string Modifier(string id, string name, string lines)
    {
        return "{ \"type\": \"modifier\", \"id\": \"" + id + "\", \"name\": { \"key\": \"" + id + ".Name\", \"text\": \"" + name + "\" }, \"lines\": [ " + lines + " ] }";
    }

    private static string Skill(string id, string name, int most)
    {
        return "{ \"type\": \"attribute\", \"id\": \"" + id + "\", \"name\": { \"key\": \"" + id + ".Name\", \"text\": \"" + name + "\" }, \"most\": " + most + " }";
    }

    private string ReadText(string path)
    {
        byte[] bytes = _builder.Content.Read(path);
        return System.Text.Encoding.UTF8.GetString(bytes);
    }
}
