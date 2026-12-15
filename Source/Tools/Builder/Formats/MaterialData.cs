using System.Numerics;


using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>How a mesh part looks: a base color, multiplied by its texture when it has one.</summary>
public sealed record MaterialData(Vector4 BaseColor, DdsImage? BaseColorTexture);
