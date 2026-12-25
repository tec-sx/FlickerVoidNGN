using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Core.Vehicles;

/// <summary>What the stage takes hold of: the vehicle's file as edited, the part chosen, and how a change of the file is kept.</summary>
public interface IVehicleEditing
{
    VehicleFile File { get; }

    /// <summary>The id of the part chosen, as the outliner lists it; empty for none.</summary>
    string ChosenId { get; }

    void Choose(string id);

    /// <summary>Keeps the file as it was changed, shown at once.</summary>
    void Keep();
}
