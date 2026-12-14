namespace FlickerVoid.EngineLegacy.Hosting;

/// <summary>Takes pictures of the scene as it is drawn, before any interface is drawn over it.</summary>
public interface IScenePictures
{
    /// <summary>Asks for a picture of the next frame's scene, handed over a few frames later, once the GPU has drawn it.</summary>
    void TakePicture(Action<ScenePicture> taken);
}
