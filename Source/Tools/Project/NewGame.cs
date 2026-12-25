using System.Xml.Linq;

namespace Straylight.Tools.Project;

/// <summary>Makes a new game from the engine's <c>Templates/Game</c>, a floor, a light and a camera, with the extensions and kits asked for in its <c>Config/Build.props</c>.</summary>
public sealed class NewGame
{
    private const string TemplateName = "Template";

    private readonly ProjectCatalog _kits;
    private readonly ProjectCatalog _extensions;
    private readonly List<string> _listedExtensions = new List<string>();
    private readonly List<string> _listedKits = new List<string>();

    public NewGame(ProjectCatalog kits, ProjectCatalog extensions)
    {
        _kits = kits;
        _extensions = extensions;
        _listedExtensions.Add("Camera");
    }

    public void AddExtension(string name)
    {
        CheckName(name, _extensions, "extension");
        AddOnce(_listedExtensions, name);
    }

    /// <summary>Lists the kit, after the kits it uses, and the extensions it uses.</summary>
    public void AddKit(string name)
    {
        CheckName(name, _kits, "kit");
        foreach (string used in _kits.FindUses(name, _extensions))
        {
            AddOnce(_listedExtensions, used);
        }

        foreach (string used in _kits.FindUses(name, _kits))
        {
            AddKit(used);
        }

        AddOnce(_listedKits, name);
    }

    /// <summary>Writes the game into a new folder of its name in <paramref name="parent"/>; gives that folder.</summary>
    public string Write(string parent, string name)
    {
        CheckGameName(name);
        string folder = Path.Combine(Path.GetFullPath(parent), name);
        if (Directory.Exists(folder))
        {
            throw new IOException(folder + " is there already.");
        }

        string template = Path.Combine(_kits.Engine, "Templates", "Game");
        RenamedCopy.Write(template, folder, TemplateName, name);
        string list = Path.Combine(folder, "Source", "Game", "Config", "Build.props");
        XDocument document = XDocument.Load(list, LoadOptions.PreserveWhitespace);
        XElement extensions = document.Root!.Element("ItemGroup")!.Element("Extension")!;
        extensions.SetAttributeValue("Include", string.Join(';', _listedExtensions));
        if (_listedKits.Count > 0)
        {
            XAttribute kits = new XAttribute("Include", string.Join(';', _listedKits));
            extensions.AddAfterSelf("\n    ", new XElement("Module", kits));
        }

        File.WriteAllText(list, document.ToString(SaveOptions.DisableFormatting));
        return folder;
    }

    private static void AddOnce(List<string> names, string name)
    {
        if (!names.Contains(name))
        {
            names.Add(name);
        }
    }

    private static void CheckName(string name, ProjectCatalog catalog, string kind)
    {
        if (catalog.FindFolder(name) is null)
        {
            string names = string.Join(", ", catalog.Names);
            throw new InvalidOperationException("The engine has no " + kind + " called " + name + ". It has " + names + ".");
        }
    }

    /// <summary>The name is a namespace, a class and a program's: letters and digits, a letter first.</summary>
    private static void CheckGameName(string name)
    {
        bool fits = name.Length > 0 && char.IsAsciiLetter(name[0]);
        foreach (char character in name)
        {
            fits &= char.IsAsciiLetterOrDigit(character);
        }

        if (!fits)
        {
            throw new InvalidOperationException("'" + name + "' can't name a game: use letters and digits, starting with a letter.");
        }
    }
}
