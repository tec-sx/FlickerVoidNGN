using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace FlickerVoid.Tools.Builder.Formats;

/// <summary>A source content folder and the folder of the running game it is built into; engine folders hold the engine's own content, such as its shaders.</summary>
public sealed record ContentBuildFolder(string Source, string Output, bool Engine = false);
