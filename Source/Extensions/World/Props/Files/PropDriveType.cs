namespace Straylight.Extensions.Props.Files;

/// <summary>What moves a part: a motor between shut and open, nothing (it swings by itself), or another part's opening.</summary>
public enum PropDriveType : byte
{
    Toggle,
    Free,
    Follows,
}
