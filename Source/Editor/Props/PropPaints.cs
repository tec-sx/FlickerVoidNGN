namespace Straylight.Editor.Props;

/// <summary>What a part can be painted with, by the materials' files: woods, paints, glazes, metals, stone, cloth, leather and glass.</summary>
public static class PropPaints
{
    private const string Props = "Extensions/Props/Materials/";
    private const string Engine = "Engine/Rendering/Materials/";
    private const string End = ".slmat";

    public static readonly string[] Files = new string[]
    {
        Props + "Pine" + End, Props + "Oak" + End, Props + "Dark Wood" + End, Props + "Red Paint" + End, Props + "Teal Paint" + End,
        Engine + "Painted Metal" + End, Props + "Cream Glaze" + End, Props + "Blue Glaze" + End, Props + "Clay" + End, Engine + "Brick" + End,
        Engine + "Stone" + End, Engine + "Brass" + End, Engine + "Steel" + End, Engine + "Chrome" + End, Props + "Iron" + End,
        Props + "Wicker" + End, Props + "Sackcloth" + End, Engine + "Fabric" + End, Props + "Red Leather" + End, Props + "Green Leather" + End,
        Props + "Pages" + End, Props + "Lamp Shade" + End, Engine + "Wax" + End, Engine + "Plastic" + End, Engine + "Rubber" + End,
        Props + "Clear Glass" + End, Engine + "Bottle" + End,
    };
}
