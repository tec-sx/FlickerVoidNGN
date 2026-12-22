using System.Runtime.InteropServices;

namespace Straylight.Framework.Interface.UI.Controls;

/// <summary>
/// Reads and sets a control's numbers by Noesis's own functions, for a control that changes every frame: <c>GetValue</c> and
/// <c>SetValue</c> hand each number over as an object of its own.
/// </summary>
internal static partial class NativeValues
{
    private const string Library = "Noesis";

    public static float GetFloat(Noesis.DependencyObject element, Noesis.DependencyProperty property)
    {
        nint handle = Noesis.BaseComponent.getCPtr(element).Handle;
        nint name = Noesis.BaseComponent.getCPtr(property).Handle;
        byte isNull;
        return Noesis_DependencyGet_Float(handle, name, 0, out isNull);
    }

    public static int GetInt(Noesis.DependencyObject element, Noesis.DependencyProperty property)
    {
        nint handle = Noesis.BaseComponent.getCPtr(element).Handle;
        nint name = Noesis.BaseComponent.getCPtr(property).Handle;
        byte isNull;
        return Noesis_DependencyGet_Int(handle, name, 0, out isNull);
    }

    public static void SetFloat(Noesis.DependencyObject element, Noesis.DependencyProperty property, float value)
    {
        nint handle = Noesis.BaseComponent.getCPtr(element).Handle;
        nint name = Noesis.BaseComponent.getCPtr(property).Handle;
        Noesis_DependencySet_Float(handle, name, value, 0, 0);
    }

    [LibraryImport(Library)]
    private static partial float Noesis_DependencyGet_Float(nint element, nint property, byte isNullable, out byte isNull);

    [LibraryImport(Library)]
    private static partial int Noesis_DependencyGet_Int(nint element, nint property, byte isNullable, out byte isNull);

    [LibraryImport(Library)]
    private static partial void Noesis_DependencySet_Float(nint element, nint property, float value, byte isNullable, byte isNull);
}
