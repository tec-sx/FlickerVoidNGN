using System;
using Microsoft.CodeAnalysis;

namespace Straylight.Tools.ViewGenerator;

/// <summary>What the build writes for a view model, or what keeps it from doing so; two of the same words are the same.</summary>
internal sealed class ModelSource : IEquatable<ModelSource>
{
    public readonly string FileName;
    public readonly string Text;

    /// <summary>What is wrong with the class, or null.</summary>
    public readonly Diagnostic? Problem;

    public ModelSource(string fileName, string text, Diagnostic? problem)
    {
        FileName = fileName;
        Text = text;
        Problem = problem;
    }

    public bool Equals(ModelSource? other)
    {
        return other != null
            && FileName == other.FileName
            && Text == other.Text
            && Equals(Problem, other.Problem);
    }

    public override bool Equals(object? other)
    {
        return Equals(other as ModelSource);
    }

    public override int GetHashCode()
    {
        return Text.GetHashCode();
    }
}
