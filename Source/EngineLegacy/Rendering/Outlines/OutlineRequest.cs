using System.Numerics;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Rendering.Outlines;

/// <summary>One source's wish to outline an entity in a colour, over the wishes of lower priority.</summary>
public readonly record struct OutlineRequest(Tag Source, Vector3 Color, int Priority);
