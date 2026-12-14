using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Textures;

namespace FlickerVoid.EngineLegacy.Hosting;

/// <summary>Something drawn over the rendered scene in the window each frame, such as the debug interface.</summary>
public interface IFrameOverlay : IDisposable
{
    void Update(float deltaSeconds);

    void Draw(ICommandList commands, ITexture target);
}
