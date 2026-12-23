namespace Straylight.Extensions.Props.Files;

/// <summary>A paint of a prop by its name: its material, and the twins it takes when worn and when burnt; an empty twin changes nothing.</summary>
public struct PropLook
{
    public string Name;
    public string File;
    public string Worn;
    public string Burnt;
}
