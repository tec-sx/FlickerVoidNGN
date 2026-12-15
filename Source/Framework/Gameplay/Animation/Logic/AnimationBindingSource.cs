using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>Reads a value a binding fills a parameter from, off the character's entity, on the main thread.</summary>
public delegate float AnimationBindingSource(Entity entity);
