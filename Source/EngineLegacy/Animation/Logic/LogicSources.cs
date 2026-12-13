using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Gameplay.Facts;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>
/// What characters' logic reads beyond the character: the world its bindings read, the facts its conditions read, the binding
/// sources and the player of the timelines its motion entries play.
/// </summary>
internal sealed record LogicSources(World World, IFactDatabase Facts, AnimationBindings Bindings, TimelinePlayer? Timelines = null);
