using Jolt = JoltPhysicsSharp;

namespace FlickerVoid.EngineLegacy.Physics;

/// <summary>Lets queries pass through some bodies, such as the one a guard looks out from or those an interactor's trace leaves out.</summary>
internal sealed class IgnoredBodyFilter : Jolt.BodyFilter
{
    public HashSet<Jolt.BodyID> Ignored { get; } = [];

    protected override bool ShouldCollide(Jolt.BodyID bodyID) => !Ignored.Contains(bodyID);

    protected override bool ShouldCollideLocked(Jolt.Body body) => !Ignored.Contains(body.ID);
}
