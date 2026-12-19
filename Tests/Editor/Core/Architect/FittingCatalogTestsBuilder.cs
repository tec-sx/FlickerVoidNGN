namespace Straylight.Editor.Core.Tests.Architect;

/// <summary>Template texts with and without a fitting row, as the packs hold them.</summary>
internal sealed class FittingCatalogTestsBuilder
{
    public const string Window = "{ \"entities\": [ { \"id\": \"0000000000000001\", \"name\": \"Window\", \"fitting\": { \"width\": 1.2, \"height\": 1, \"anchor\": \"free\", \"lift\": 0.9 } } ] }";

    public const string Lamp = "{ \"entities\": [ { \"id\": \"0000000000000001\", \"name\": \"Lamp\", \"pointLight\": {} } ] }";

    public string WindowPath
    {
        get { return "Extensions/Architect/Fittings/Window.slentity"; }
    }
}
