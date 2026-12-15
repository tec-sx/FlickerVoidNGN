using System;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Views;

/// <summary>
/// The library under test in a game's interface, reading the test assembly's views, with a folder on disk to write the views'
/// sources into, which it reads first once asked to.
/// </summary>
public sealed class ViewLibraryTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "views-" + Guid.NewGuid().ToString("N"));

    public ViewLibraryTestsBuilder()
    {
        Directory.CreateDirectory(_folder);
    }

    public UIManagerTestsBuilder Game { get; } = new UIManagerTestsBuilder();

    public ViewLibrary Build()
    {
        Game.Build();
        return Game.UI.Views;
    }

    /// <summary>A view of one text block named Text, showing the text.</summary>
    public static string Label(string text)
    {
        return "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">"
            + "<TextBlock x:Name=\"Text\" Text=\"" + text + "\" /></Grid>";
    }

    /// <summary>Writes a XAML file into the source folder at its path there.</summary>
    public void WriteSource(string path, string xaml)
    {
        string file = Path.Combine(_folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, xaml);
    }

    /// <summary>The library reads the test assembly's XAML from the source folder first.</summary>
    public void UseSourceFolder()
    {
        Game.UI.Views.AddSource(typeof(ViewLibraryTestsBuilder).Assembly, _folder);
    }

    /// <summary>Runs frames until the text block named Text of the view changes or the time is up, and gives its text then.</summary>
    public string FramesUntilChanged(View view, TimeSpan limit)
    {
        Noesis.TextBlock text = UIManagerTestsBuilder.Find<Noesis.TextBlock>(view, "Text");
        string before = text.Text;
        DateTime end = DateTime.UtcNow + limit;
        while (DateTime.UtcNow < end)
        {
            Game.Frame();
            text = UIManagerTestsBuilder.Find<Noesis.TextBlock>(view, "Text");
            if (text.Text != before)
            {
                return text.Text;
            }

            Thread.Sleep(10);
        }

        return text.Text;
    }

    /// <summary>An assembly made in memory whose metadata names the folder as the one its XAML is written in.</summary>
    public static Assembly AssemblyNaming(string folder)
    {
        Type[] arguments = new Type[] { typeof(string), typeof(string) };
        ConstructorInfo metadata = typeof(AssemblyMetadataAttribute).GetConstructor(arguments)!;
        object[] values = new object[] { ViewLibrary.SourceFolderKey, folder };
        CustomAttributeBuilder attribute = new CustomAttributeBuilder(metadata, values);
        AssemblyName name = new AssemblyName("Interface" + Guid.NewGuid().ToString("N"));
        CustomAttributeBuilder[] attributes = new CustomAttributeBuilder[] { attribute };
        return AssemblyBuilder.DefineDynamicAssembly(name, AssemblyBuilderAccess.Run, attributes);
    }

    public void Dispose()
    {
        Game.Dispose();
        Directory.Delete(_folder, true);
    }
}
