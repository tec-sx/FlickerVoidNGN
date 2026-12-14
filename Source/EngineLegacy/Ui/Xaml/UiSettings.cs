using FlickerVoid.EngineLegacy.Runtime.Debugging;

namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>The interface's size as a console variable (<c>ui.Size</c>), which settings files keep and a view follows as its size factor.</summary>
public sealed class UiSettings
{
    public const float SmallestSize = 0.75f;

    public const float LargestSize = 1.25f;

    public UiSettings()
    {
        Size.Changed += _ => Changed?.Invoke();
    }

    /// <summary>Raised when the variable is set.</summary>
    public event Action? Changed;

    public ConsoleVariable<float> Size { get; } = ConsoleVariable.Create(
        "ui.Size", "The interface's size, from 0.75 to 1.25 of the size that fits it to the window.", 1f);

    public void Register(IDebugConsole console) => console.Add(Size);

    /// <summary>Sizes the view as the variable says, kept within the sizes the interface is made for.</summary>
    public void Apply(XamlView view)
    {
        view.SizeFactor = Math.Clamp(Size.Value, SmallestSize, LargestSize);
    }
}
