using System.Reflection;

namespace FlickerVoid.Engine.Ui.Xaml;

/// <summary>
/// Lets Noesis read XAML, fonts and images from an assembly's embedded resources, named by their path (<c>Hud/HudView.xaml</c>,
/// <c>Fonts/Rajdhani-Regular.ttf</c>, <c>Images/MapGrid.png</c>), so a game's interface ships inside its assembly, NativeAOT
/// builds included. A project embeds a folder with
/// <c>&lt;EmbeddedResource Include="Assets/**" LogicalName="%(RecursiveDir)%(Filename)%(Extension)" /&gt;</c>. Images named by a
/// file URI are read from the disk, such as a save's picture; a query after the URI (<c>?2</c>) shows a file written again anew.
/// </summary>
public static class AssemblyResources
{
    /// <summary>Sets Noesis's XAML, font and image providers to read from the assembly. Start <see cref="NoesisRuntime"/> first.</summary>
    public static void Use(Assembly assembly)
    {
        Resources resources = new(assembly);
        Noesis.GUI.SetXamlProvider(new XamlFiles(resources));
        Noesis.GUI.SetFontProvider(new FontFiles(resources));
        Noesis.GUI.SetTextureProvider(new ImageFiles(resources));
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

    /// <summary>
    /// The path of the file a URI names, without the query that tells a picture written again from the last. Noesis hands a file URI
    /// on as it is on Linux (<c>file:///tmp/Picture.png?2</c>) but as a drive's path on Windows (<c>C:/Saves/Picture.png?2</c>), which
    /// <see cref="Uri"/> reads as a file whose name holds the query.
    /// </summary>
    internal static string FilePathOf(Uri file)
    {
        string path = file.LocalPath;
        bool drivePath = !file.OriginalString.StartsWith(Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase);
        int query = path.IndexOf('?', StringComparison.Ordinal);
        if (!drivePath || query < 0)
        {
            return path;
        }

        return path[..query];
    }

    /// <summary>
    /// An assembly's resources by path with forward slashes: MSBuild names them with the build machine's separator, so a resource
    /// embedded on Windows is <c>Views\Shapes.xaml</c>.
    /// </summary>
    private sealed class Resources
    {
        private readonly Assembly _assembly;
        private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);

        public Resources(Assembly assembly)
        {
            _assembly = assembly;
            foreach (string name in assembly.GetManifestResourceNames())
            {
                _names[name.Replace('\\', '/')] = name;
            }
        }

        public string AssemblyName => _assembly.GetName().Name ?? "";

        public IEnumerable<string> Names => _names.Keys;

        public Stream? Open(string name)
        {
            if (!_names.TryGetValue(name, out string? resource))
            {
                return null;
            }

            return _assembly.GetManifestResourceStream(resource);
        }
    }

    private sealed class XamlFiles(Resources resources) : Noesis.XamlProvider
    {
        public override Stream LoadXaml(Uri uri)
        {
            string name = ToName(uri);
            return resources.Open(name) ?? throw new FileNotFoundException($"No XAML named {name} in {resources.AssemblyName}.");
        }
    }

    private sealed class FontFiles(Resources resources) : Noesis.FontProvider
    {
        public override void ScanFolder(Uri folder)
        {
            string prefix = ToName(folder).TrimEnd('/');
            if (prefix.Length > 0)
            {
                prefix += "/";
            }

            foreach (string name in resources.Names)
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
            return resources.Open(name) ?? throw new FileNotFoundException($"No font named {name} in {resources.AssemblyName}.");
        }
    }

    private sealed class ImageFiles(Resources resources) : Noesis.FileTextureProvider
    {
        public override Stream OpenStream(Uri filename)
        {
            if (filename.IsAbsoluteUri && filename.IsFile)
            {
                string path = FilePathOf(filename);
                return OpenFile(path)!;
            }

            string name = ToName(filename);
            return resources.Open(name)!;
        }

        /// <summary>The file, or null when it is missing or can't be read, which Noesis logs as an image not found.</summary>
        private static FileStream? OpenFile(string path)
        {
            try
            {
                return File.OpenRead(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
