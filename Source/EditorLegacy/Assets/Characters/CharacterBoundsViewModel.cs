using System.Numerics;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>The Character tab's Bounds (board 5): the joints the bounds hold and how far past them they reach.</summary>
public sealed partial class CharacterBoundsViewModel(CharacterDocument document) : ObservableObject
{
    /// <summary>The joints the bounds hold, as their field sets them.</summary>
    public IReadOnlyList<string> Include
    {
        get => document.File.Bounds.Include;
        set
        {
            if (value.SequenceEqual(Include))
            {
                return;
            }

            JsonArray array = [.. value.Select(static joint => (JsonNode)joint)];
            document.Edit(own => CharacterJson.Child(own, "bounds")["include"] = array);
        }
    }

    public float ExtendX
    {
        get => document.File.Bounds.Extend.X;
        set => SetExtend(document.File.Bounds.Extend with { X = value });
    }

    public float ExtendY
    {
        get => document.File.Bounds.Extend.Y;
        set => SetExtend(document.File.Bounds.Extend with { Y = value });
    }

    public float ExtendZ
    {
        get => document.File.Bounds.Extend.Z;
        set => SetExtend(document.File.Bounds.Extend with { Z = value });
    }

    public void Refresh() => OnPropertyChanged(string.Empty);

    private void SetExtend(Vector3 extend)
    {
        if (extend == document.File.Bounds.Extend)
        {
            return;
        }

        document.Edit(own => CharacterJson.Child(own, "bounds")["extend"] = new JsonArray(extend.X, extend.Y, extend.Z));
    }
}
