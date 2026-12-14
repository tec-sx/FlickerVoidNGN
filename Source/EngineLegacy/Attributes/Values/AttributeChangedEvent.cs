using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Attributes.Values;

/// <summary>An attribute's current value changed.</summary>
public readonly record struct AttributeChangedEvent(Entity Owner, Tag Attribute, float OldValue, float NewValue);
