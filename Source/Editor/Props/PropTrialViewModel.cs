using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Props;

namespace Straylight.Editor.Props;

/// <summary>The bar over the view: what the tool in hand waits for, and the trial with what can be done to the prop in it.</summary>
public sealed class PropTrialViewModel : ObservableObject
{
    private readonly PropStage _stage;

    public PropTrialViewModel(PropStage stage)
    {
        _stage = stage;
        ToggleCommand = new RelayCommand(Toggle);
        KnockCommand = new RelayCommand(stage.Trial.Knock);
        BreakCommand = new RelayCommand(stage.Trial.Break);
        LightCommand = new RelayCommand(stage.Trial.Light);
        PourCommand = new RelayCommand(stage.Trial.Pour);
        PutBackCommand = new RelayCommand(stage.Trial.PutBack);
        stage.Trial.Changed += Show;
        stage.ToolsChanged += Show;
    }

    public IRelayCommand ToggleCommand { get; }

    public IRelayCommand KnockCommand { get; }

    public IRelayCommand BreakCommand { get; }

    public IRelayCommand LightCommand { get; }

    public IRelayCommand PourCommand { get; }

    public IRelayCommand PutBackCommand { get; }

    public bool IsRunning
    {
        get { return _stage.Trial.IsRunning; }
    }

    public string LightName
    {
        get
        {
            if (_stage.Trial.IsBurning)
            {
                return "Put out";
            }

            return "Set on fire";
        }
    }

    /// <summary>What just happened in the trial, or what the tool in hand waits for.</summary>
    public string Told
    {
        get
        {
            if (IsRunning)
            {
                return _stage.Trial.Told;
            }

            return _stage.Hint;
        }
    }

    public bool HasTold
    {
        get { return Told.Length > 0; }
    }

    private void Show()
    {
        OnPropertyChanged(string.Empty);
    }

    private void Toggle()
    {
        _stage.Try(!IsRunning);
        Show();
    }
}
