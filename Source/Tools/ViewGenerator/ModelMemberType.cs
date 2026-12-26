namespace Straylight.Tools.ViewGenerator;

/// <summary>What a view gets from a member, by the names of the Framework's <c>ViewValueType</c>.</summary>
internal enum ModelMemberType
{
    Switch,
    Number,
    Choice,
    Text,
    Point,
    Color,
    Model,
    List,
    Object,
    Action,
}
