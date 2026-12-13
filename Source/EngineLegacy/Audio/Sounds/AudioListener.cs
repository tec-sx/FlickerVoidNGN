namespace FlickerVoid.EngineLegacy.Audio.Sounds;

/// <summary>Marks the entity whose ears hear the world, such as the protagonist; they turn with the camera, so the left of the screen sounds from the left.</summary>
public struct AudioListener
{
    public AudioListener()
    {
    }

    public float Height { get; set; } = 1.5f;
}
