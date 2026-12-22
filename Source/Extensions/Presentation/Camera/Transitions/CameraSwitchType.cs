namespace Straylight.Extensions.Presentation.Camera.Transitions;

/// <summary>What a switch does to the stack: the live camera's place taken, a camera laid over it, or the live one taken off to the one under.</summary>
public enum CameraSwitchType : byte
{
    Switch,
    Push,
    Pop,
}
