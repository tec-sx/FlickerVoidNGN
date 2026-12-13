using Arch.Core;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>Reads a value a binding fills a parameter from, off the character's entity, on the calling thread.</summary>
public delegate float AnimationBindingSource(World world, Entity entity);
