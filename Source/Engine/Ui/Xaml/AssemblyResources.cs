using System.Reflection;

namespace FlickerVoid.Engine.Ui.Xaml;

/// <summary>
/// Lets Noesis read XAML, fonts and images from an assembly's embedded resources, named by their path (<c>Hud/HudView.xaml</c>,
/// <c>Fonts/Rajdhani-Regular.ttf</c>, <c>Images/MapGrid.png</c>), so a game's interface ships inside its assembly, NativeAOT
/// builds included. A project embeds a folder with
/// <c>&lt;EmbeddedResource Include="Assets/**" LogicalName="%(RecursiveDir)%(Filename)%(Extension)" /&gt;</c>.
/// </summary>
public static class AssemblyResources
{
    /// <summary>Sets Noesis's XAML, font and image providers to read from the assembly. Start <see cref="NoesisRuntime"/> first.</summary>
    public static void Use(Assembly assembly)
    {
        Noesis.GUI.SetXamlProvider(new XamlFiles(assembly));
        Noesis.GUI.SetFontProvider(new FontFiles(assembly));
        Noesis.GUI.SetTextureProvider(new ImageFiles(assembly));
    }

    /// <summary>The resource name a URI names: its path without a leading slash, a pack prefix or backslashes.</summary>
    internal static string ToName(Uri uri)
    {
        string path = uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString;
        path = path.Replace('\\', '/');
        const string pack = "pack://application:,,,";
        if (path.StartsWith(pack, StringComparison.Ordinal))
        {
            path = path[pack.Length..];
        }

        return Uri.UnescapeDataString(path.TrimStart('/'));
    }

    private sealed class XamlFiles(Assembly assembly) : Noesis.XamlProvider
    {
        public override Stream LoadXaml(Uri uri)
        {
            string name = ToName(uri);
            return assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException($"No XAML named {name} in {assembly.GetName().Name}.");
        }
    }

    private sealed class FontFiles(Assembly assembly) : Noesis.FontProvider
    {
        public override void ScanFolder(Uri folder)
        {
            string prefix = ToName(folder).TrimEnd('/');
            if (prefix.Length > 0)
            {
                prefix += "/";
            }

            foreach (string name in assembly.GetManifestResourceNames())
            {
                if (!name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                string file = name[prefix.Length..];
                bool isFont = file.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".otf", StringComparison.OrdinalIgnoreCase);
                if (isFont && !file.Contains('/'))
                {
                    RegisterFont(folder, file);
                }
            }
        }

        public override Stream OpenFont(Uri folder, string filename)
        {
            string prefix = ToName(folder).TrimEnd('/');
            string name = prefix.Length > 0 ? $"{prefix}/{filename}" : filename;
            return assembly.GetManifestResourceStream(name) ?? throw new FileNotFoundException($"No font named {name} in {assembly.GetName().Name}.");
        }
    }

    private sealed class ImageFiles(Assembly assembly) : Noesis.FileTextureProvider
    {
        public override Stream OpenStream(Uri filename)
        {
            string name = ToName(filename);
            return assembly.GetManifestResourceStream(name)!;
        }
    }
}
