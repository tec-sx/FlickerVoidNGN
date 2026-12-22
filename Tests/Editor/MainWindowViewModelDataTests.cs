using System;

using Straylight.Editor.Assets;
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
}
