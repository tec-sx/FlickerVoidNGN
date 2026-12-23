using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Vehicles.Rules;

/// <summary>The vehicle a condition or an effect is about: the <c>entity</c> it names, else the rule's target, or the vehicle either is a part of.</summary>
internal readonly struct VehicleSubject
{
    private readonly VehicleTable _vehicles;
    private readonly EntityNames _names;
    private readonly EntityId _id;

    public VehicleSubject(VehicleTable vehicles, EntityNames names, FieldReader fields)
    {
        _vehicles = vehicles;
        _names = names;
        _id = fields.Id("entity"u8);
    }

    /// <summary>None when it is no vehicle.</summary>
    public Entity Find(in RuleContext context)
    {
        Entity entity = context.Target;
        if (!_id.IsNone)
        {
            entity = _names.Find(_id);
        }

        return _vehicles.FindVehicle(entity);
    }
}
