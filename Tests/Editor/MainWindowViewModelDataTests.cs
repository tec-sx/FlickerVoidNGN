using System;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Data;
using Straylight.Editor.Core.Inspector;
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

    private static NumberFieldViewModel Volume(DataObjectViewModel form)
    {
        foreach (FieldViewModel field in form.Fields)
        {
            if (field.Label == "Volume")
            {
                return (NumberFieldViewModel)field;
            }
        }

        throw new InvalidOperationException("The form has no volume.");
    }
}
