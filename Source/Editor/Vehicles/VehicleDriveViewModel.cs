using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Vehicles;

namespace Straylight.Editor.Vehicles;

/// <summary>The bar over the view that starts a test drive and tells what it measured.</summary>
public sealed class VehicleDriveViewModel : ObservableObject
{
    private readonly VehicleStage _stage;

    public VehicleDriveViewModel(VehicleStage stage)
    {
        _stage = stage;
        ToggleCommand = new RelayCommand(Toggle);
        stage.DriveChanged += Show;
    }

    public IRelayCommand ToggleCommand { get; }

    public bool IsDriving
    {
        get { return _stage.IsDriving; }
    }

    public bool CanDrive
    {
        get { return _stage.CanDrive; }
    }

    public string Tip
    {
        get
        {
            if (!CanDrive)
            {
                return "A test drive needs wheels and a seat that drives; a boat is tried on a scene's water.";
            }

            return "Test drive (T): W, A, S and D drive, the space bar is the hand brake, Esc puts it back";
        }
    }

    public string Speed
    {
        get { return _stage.Reading.Speed.ToString("0") + " km/h"; }
    }

    /// <summary>What was measured so far, or how to have it measured.</summary>
    public string Measured
    {
        get
        {
            VehicleReading reading = _stage.Reading;
            if (reading.Seconds <= 0)
            {
                return "W, A, S, D and Space";
            }

            string text = "0 to 50 in " + reading.Seconds.ToString("0.0") + " s";
            if (reading.Metres > 0)
            {
                text += ", stopped in " + reading.Metres.ToString("0") + " m";
            }

            return text;
        }
    }

    /// <summary>Tells the bar to look again, as when the vehicle got its first wheels.</summary>
    public void Show()
    {
        OnPropertyChanged(string.Empty);
    }

    private void Toggle()
    {
        _stage.Drive(!_stage.IsDriving);
        Show();
    }
}
