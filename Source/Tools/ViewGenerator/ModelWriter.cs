using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Straylight.Tools.ViewGenerator;

/// <summary>Writes the other part of a view model's class: what a view reads, sets and runs of it, by number.</summary>
internal static class ModelWriter
{
    private const string Models = "global::Straylight.Framework.Elements.Models.";

    public static ModelSource Write(INamedTypeSymbol type, ClassDeclarationSyntax declaration)
    {
        string name = type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
        string fileName = name + ".View.g.cs";
        Diagnostic? problem = FindProblem(type, declaration);
        if (problem != null)
        {
            return new ModelSource(fileName, string.Empty, problem);
        }

        List<ModelMember> members = ModelReader.Read(type);
        string typeName = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string viewType = type.Name + "ViewType";
        StringBuilder text = new StringBuilder();
        text.Append("// Written by the build for the views that show ").Append(name).Append(".\n#nullable enable\n\n");
        if (!type.ContainingNamespace.IsGlobalNamespace)
        {
            text.Append("namespace ").Append(type.ContainingNamespace.ToDisplayString()).Append(";\n\n");
        }

        text.Append("partial class ").Append(type.Name).Append("\n{\n");
        text.Append("    public override ").Append(Models).Append("ViewModelType ModelType\n    {\n        get\n        {\n            return ");
        text.Append(viewType).Append(".Instance;\n        }\n    }\n}\n\n");
        text.Append("file sealed class ").Append(viewType).Append(" : ").Append(Models).Append("ViewModelType\n{\n");
        text.Append("    public static readonly ").Append(viewType).Append(" Instance = new ").Append(viewType).Append("();\n\n");
        text.Append("    private ").Append(viewType).Append("()\n        : base(\"").Append(name).Append("\", new ").Append(Models).Append("ViewProperty[]\n        {\n");
        for (int i = 0; i < members.Count; i++)
        {
            WriteProperty(text, members[i]);
        }

        text.Append("        })\n    {\n    }\n\n");
        WriteRead(text, members, typeName);
        WriteWrite(text, members, typeName);
        WriteRun(text, members, typeName);
        text.Append("}\n");
        return new ModelSource(fileName, text.ToString(), null);
    }

    private static Diagnostic? FindProblem(INamedTypeSymbol type, ClassDeclarationSyntax declaration)
    {
        Location place = declaration.Identifier.GetLocation();
        if (type.ContainingType != null || type.IsGenericType)
        {
            return Diagnostic.Create(Problems.Nested, place, type.Name);
        }

        if (!declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return Diagnostic.Create(Problems.NotPartial, place, type.Name);
        }

        return null;
    }

    private static void WriteProperty(StringBuilder text, ModelMember member)
    {
        string isWritable = "false";
        if (member.IsWritable)
        {
            isWritable = "true";
        }

        text.Append("            new ").Append(Models).Append("ViewProperty(\"").Append(member.Name).Append("\", ");
        List<IFieldSymbol>? choices = member.GetChoices();
        if (choices == null)
        {
            text.Append(Models).Append("ViewValueType.").Append(member.Type.ToString()).Append(", ").Append(isWritable).Append("),\n");
            return;
        }

        text.Append(isWritable).Append(", new string[] { ");
        for (int i = 0; i < choices.Count; i++)
        {
            text.Append('"').Append(choices[i].Name).Append("\", ");
        }

        text.Append("}, new long[] { ");
        for (int i = 0; i < choices.Count; i++)
        {
            string number = System.Convert.ToString(choices[i].ConstantValue, CultureInfo.InvariantCulture)!;
            text.Append("unchecked((long)").Append(number).Append("), ");
        }

        text.Append("}),\n");
    }

    private static void WriteRead(StringBuilder text, List<ModelMember> members, string typeName)
    {
        text.Append("    public override void Read(").Append(Models).Append("ViewModel model, int property, ref ").Append(Models).Append("ViewValue value)\n    {\n");
        StringBuilder cases = new StringBuilder();
        for (int i = 0; i < members.Count; i++)
        {
            ModelMember member = members[i];
            string value = "shown." + member.Name;
            string set = "value.Set(" + value + ");";
            switch (member.Type)
            {
                case ModelMemberType.Action:
                    continue;
                case ModelMemberType.Number:
                    set = "value.Set((double)" + value + ");";
                    break;
                case ModelMemberType.Choice:
                    set = "value.SetChoice((long)" + value + ");";
                    break;
                case ModelMemberType.List:
                    set = "value.SetList(" + value + ");";
                    break;
                case ModelMemberType.Object:
                    set = "value.SetObject(" + value + ");";
                    break;
            }

            WriteCase(cases, i, set);
        }

        WriteSwitch(text, typeName, "property", cases);
        text.Append('\n');
    }

    private static void WriteWrite(StringBuilder text, List<ModelMember> members, string typeName)
    {
        text.Append("    public override void Write(").Append(Models).Append("ViewModel model, int property, in ").Append(Models).Append("ViewValue value)\n    {\n");
        StringBuilder cases = new StringBuilder();
        for (int i = 0; i < members.Count; i++)
        {
            ModelMember member = members[i];
            if (!member.IsWritable)
            {
                continue;
            }

            string typed = member.Symbol!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            string value;
            switch (member.Type)
            {
                case ModelMemberType.Switch:
                    value = "value.Number != 0";
                    break;
                case ModelMemberType.Choice:
                    value = "(" + typed + ")(long)value.Number";
                    break;
                case ModelMemberType.Number:
                    value = "(" + typed + ")value.Number";
                    break;
                case ModelMemberType.Point:
                    value = "new global::System.Numerics.Vector2((float)value.Number, value.Second)";
                    break;
                case ModelMemberType.Color:
                    value = "value.Color";
                    break;
                case ModelMemberType.Text:
                    if (member.Symbol.SpecialType != SpecialType.System_String)
                    {
                        continue;
                    }

                    value = "(value.Object as string)!";
                    break;
                default:
                    value = "(value.Object as " + typed + ")!";
                    break;
            }

            WriteCase(cases, i, "shown." + member.Name + " = " + value + ";");
        }

        WriteSwitch(text, typeName, "property", cases);
        text.Append('\n');
    }

    private static void WriteRun(StringBuilder text, List<ModelMember> members, string typeName)
    {
        text.Append("    public override void Run(").Append(Models).Append("ViewModel model, int method, object? item)\n    {\n");
        StringBuilder cases = new StringBuilder();
        for (int i = 0; i < members.Count; i++)
        {
            ModelMember member = members[i];
            if (member.Type != ModelMemberType.Action)
            {
                continue;
            }

            string given = string.Empty;
            if (member.Symbol != null)
            {
                given = "(" + member.Symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ")item!";
            }

            WriteCase(cases, i, "shown." + member.Name + "(" + given + ");");
        }

        WriteSwitch(text, typeName, "method", cases);
    }

    // The body of a method that does something for some of the numbers.
    private static void WriteSwitch(StringBuilder text, string typeName, string asked, StringBuilder cases)
    {
        if (cases.Length > 0)
        {
            text.Append("        ").Append(typeName).Append(" shown = global::System.Runtime.CompilerServices.Unsafe.As<").Append(typeName).Append(">(model);\n");
            text.Append("        switch (").Append(asked).Append(")\n        {\n").Append(cases.ToString()).Append("        }\n");
        }

        text.Append("    }\n");
    }

    private static void WriteCase(StringBuilder cases, int number, string does)
    {
        cases.Append("            case ").Append(number).Append(":\n                ").Append(does).Append("\n                break;\n");
    }
}
