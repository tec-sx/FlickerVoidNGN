namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>The names the Character tab shows for its categories, on the rail's tips and over the panel.</summary>
public static class CharacterCategoryNames
{
    public static string Find(CharacterCategory category)
    {
        switch (category)
        {
            case CharacterCategory.Ik:
                return "IK";
            case CharacterCategory.Lods:
                return "LODs";
            default:
                return category.ToString();
        }
    }
}
