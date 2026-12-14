using System.Numerics;

using Arch.Core;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>An entity a timeline hangs on a character's joint this frame, placed once the character is posed.</summary>
internal readonly record struct TimelineAttachment(Entity Item, Entity Carrier, string Socket, Vector3 Offset, Quaternion Rotation);
